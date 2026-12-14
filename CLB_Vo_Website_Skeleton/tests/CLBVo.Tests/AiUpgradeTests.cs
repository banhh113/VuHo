using System.Security.Claims;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Kiểm thử nâng cấp AI (intent router + tools mới + audit + lịch sử DB):
/// - Router nhận diện đúng intent cả khi câu hỏi thiếu dấu/viết tắt và theo follow-up.
/// - Quyền: Coach bị chặn tài chính/kho/toàn CLB; Staff bị chặn tổng Admin; Member chỉ dữ liệu của mình.
/// - Số liệu thật trên SQLite tạm: đếm HLV bằng ID (không đếm chuỗi tên, không đếm trùng),
///   đếm võ sinh từng lớp, vắng hôm qua, gói của võ sinh cho Coach (không lộ giá).
/// - AiAuditLogService ghi metadata đúng, không chứa nội dung câu hỏi.
/// Không gọi Gemini/network: khi không có API key, các nhánh facts trả facts trực tiếp.
/// </summary>
[TestFixture]
public sealed class AiUpgradeTests
{
    private string _dbPath = null!;
    private DbContextOptions<AppDbContext> _options = null!;

    private const string CoachAId = "coach-a";
    private const string CoachBId = "coach-b";

    private sealed class FakeRolePermissions : IRolePermissionService
    {
        public Task<HashSet<string>> GetPermissionsAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
            => Task.FromResult(new HashSet<string>());
        public Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permissionKey, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
        public Task InvalidateAsync(string roleName) => Task.CompletedTask;
    }

    private sealed class FakeNotifications : INotificationService
    {
        public Task NotifyPermissionHoldersAsync(string permissionKey, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyUserAsync(string userId, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MarkUrlAsReadAsync(string userId, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [SetUp]
    public async Task SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"clbvo-ai-{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        await using var db = new AppDbContext(_options);
        await db.Database.EnsureCreatedAsync();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
        {
            try { File.Delete(_dbPath + suffix); } catch { /* ignore */ }
        }
    }

    private async Task<(int ClassA, int ClassB, int MemberA, int MemberB, int MemberC)> SeedAsync()
    {
        await using var db = new AppDbContext(_options);
        var coachA = new Member { FullName = "HLV A", Role = "Coach", Category = "HLV", UserId = CoachAId };
        var coachB = new Member { FullName = "HLV B", Role = "Coach", Category = "HLV", UserId = CoachBId };
        var studentA = new Member { FullName = "Võ Sinh A", Role = "Member", Category = "Võ sinh", Level = "Đai xanh" };
        var studentB = new Member { FullName = "Võ Sinh B", Role = "Member", Category = "Võ sinh" };
        var studentC = new Member { FullName = "Võ Sinh C", Role = "Member", Category = "Võ sinh" };
        var deleted = new Member { FullName = "Đã Xóa", Role = "Member", Category = "Võ sinh", IsDeleted = true };
        db.Members.AddRange(coachA, coachB, studentA, studentB, studentC, deleted);

        var classA = new ClassSchedule
        {
            Name = "VH01 Boxing", ClassCode = "VH01", DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(19, 30, 0),
            CoachUserId = CoachAId, CoachName = "HLV A", IsActive = true, Status = "Active"
        };
        var classB = new ClassSchedule
        {
            Name = "VH02 Kickboxing", ClassCode = "VH02", DayOfWeek = DayOfWeek.Tuesday,
            StartTime = new TimeSpan(19, 0, 0), EndTime = new TimeSpan(20, 30, 0),
            CoachUserId = CoachBId, CoachName = "HLV B", IsActive = true, Status = "Active"
        };
        // Lớp thứ ba của coach A để kiểm tra đếm distinct (1 HLV, 2 lớp).
        var classA2 = new ClassSchedule
        {
            Name = "VH03 Boxing 2", ClassCode = "VH03", DayOfWeek = DayOfWeek.Wednesday,
            StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(19, 0, 0),
            CoachUserId = CoachAId, CoachName = "HLV A", IsActive = true, Status = "Active"
        };
        db.ClassSchedules.AddRange(classA, classB, classA2);
        await db.SaveChangesAsync();

        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = classA.Id, MemberId = studentA.Id, Status = "Active", EnrolledAt = TimeHelper.NowVN().AddDays(-5) });
        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = classA.Id, MemberId = studentC.Id, Status = "Active", EnrolledAt = TimeHelper.NowVN().AddDays(-4) });
        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = classB.Id, MemberId = studentB.Id, Status = "Active", EnrolledAt = TimeHelper.NowVN().AddDays(-5) });
        await db.SaveChangesAsync();

        // Gói cho studentA (còn hạn, còn buổi) — giá phải KHÔNG lộ ra ở tool dành cho Coach.
        var pkg = new TrainingPackage { Name = "Gói Boxing 12 buổi", PricePerMonth = 900000m, IsActive = true };
        db.TrainingPackages.Add(pkg);
        await db.SaveChangesAsync();
        db.MemberSubscriptions.Add(new MemberSubscription
        {
            MemberId = studentA.Id,
            PackageId = pkg.Id,
            StartDate = TimeHelper.NowVN().AddDays(-10),
            EndDate = TimeHelper.NowVN().AddDays(20),
            TotalSessions = 12,
            RemainingSessions = 7,
            PriceAtPurchase = 900000m,
            Status = SubscriptionStatus.Active,
        });
        await db.SaveChangesAsync();

        // Hôm qua: studentA có điểm danh ở classA, studentC không -> vắng.
        var yesterday = TimeHelper.NowVN().AddDays(-1);
        db.AttendanceRecords.Add(new AttendanceRecord
        {
            MemberId = studentA.Id,
            ClassId = classA.Id,
            CheckInTime = yesterday.Date.AddHours(18),
            Note = "QR test"
        });
        await db.SaveChangesAsync();

        return (classA.Id, classB.Id, studentA.Id, studentB.Id, studentC.Id);
    }

    private AiToolService MakeTools()
    {
        var db = new AppDbContext(_options);
        return new AiToolService(db, new FakeRolePermissions());
    }

    // ---------- Intent router ----------
    [Test]
    public void Router_AdminCountsAndNoDiacritics()
    {
        var coachCount = AiIntentService.Classify("hip co bn hlv?", AiScope.Admin);
        Assert.That(coachCount.Intent, Is.EqualTo(AiIntentService.IntentClubCoachCount));
        Assert.That(coachCount.Tools, Does.Contain(nameof(IAiToolService.GetClubCoachCountAsync)));

        var memberCount = AiIntentService.Classify("CLB có bao nhiêu võ sinh?", AiScope.Admin);
        Assert.That(memberCount.Intent, Is.EqualTo(AiIntentService.IntentClubMemberCount));

        var perClass = AiIntentService.Classify("mỗi lớp có bao nhiêu võ sinh?", AiScope.Admin);
        Assert.That(perClass.Intent, Is.EqualTo(AiIntentService.IntentClassMemberCounts));

        var classCoach = AiIntentService.Classify("Lớp Kickboxing có bao nhiêu HLV?", AiScope.Admin);
        Assert.That(classCoach.Intent, Is.EqualTo(AiIntentService.IntentClassCoachCount));
    }

    [Test]
    public void Router_CoachDeniedFinanceAndInventory()
    {
        var revenue = AiIntentService.Classify("doanh thu thang nay bao nhieu?", AiScope.Coach);
        Assert.That(revenue.DenyReason, Is.Not.Null);
        Assert.That(revenue.Tools, Is.Empty);

        var inventory = AiIntentService.Classify("CLB còn bao nhiêu tồn kho?", AiScope.Coach);
        Assert.That(inventory.DenyReason, Is.Not.Null);

        var schedule = AiIntentService.Classify("hôm nay tôi dạy lớp nào?", AiScope.Coach);
        Assert.That(schedule.DenyReason, Is.Null);
        Assert.That(schedule.Tools, Does.Contain(nameof(IAiToolService.GetMyScheduleAsync)));
    }

    [Test]
    public void Router_StaffBlockedFromAdminTotals_MemberBlockedFromOthers()
    {
        var staffRevenue = AiIntentService.Classify("doanh thu thang nay bao nhieu?", AiScope.Staff);
        Assert.That(staffRevenue.DenyReason, Is.Not.Null.And.Contains("Staff"));

        var memberOther = AiIntentService.Classify("gói tập của hội viên khác còn bao nhiêu buổi?", AiScope.Member);
        Assert.That(memberOther.DenyReason, Is.Not.Null);

        var memberOwn = AiIntentService.Classify("gói tập của tôi còn bao nhiêu buổi?", AiScope.Member);
        Assert.That(memberOwn.DenyReason, Is.Null);
        Assert.That(memberOwn.Tools, Does.Contain(nameof(IAiToolService.GetMySubscriptionAsync)));
    }

    [Test]
    public void Router_FollowUpInheritsPreviousIntent()
    {
        var follow = AiIntentService.Classify("còn lớp kia thì sao?", AiScope.Coach, previousUserQuestion: "thông kê lớp tôi phụ trách");
        Assert.That(follow.Intent, Is.EqualTo(AiIntentService.IntentCoachClassStatistics));
    }

    // ---------- Tools: số liệu thật ----------
    [Test]
    public async Task Tools_AdminCoachCount_DistinctByIdNotName()
    {
        await SeedAsync();
        var text = await MakeTools().GetClubCoachCountAsync();
        // CoachA dạy 2 lớp nhưng chỉ đếm 1; CoachB 1 -> tổng 2 theo ID.
        Assert.That(text, Does.Contain("Tổng số HLV toàn CLB: 2"));
        Assert.That(text, Does.Contain("đang được phân công vào lớp: 2"));
    }

    [Test]
    public async Task Tools_AdminMemberCounts_PerClassAndClub()
    {
        await SeedAsync();
        var tools = MakeTools();

        var club = await tools.GetClubMemberCountAsync();
        // 3 võ sinh thật (loại 2 HLV + 1 đã xóa mềm).
        Assert.That(club, Does.Contain("Tổng số võ sinh toàn CLB: 3"));

        var perClass = await tools.GetClassMemberCountsAsync();
        Assert.That(perClass, Does.Contain("VH01"));
        Assert.That(perClass, Does.Contain("2 võ sinh"));
        Assert.That(perClass, Does.Contain("VH02"));
    }

    [Test]
    public async Task Tools_CoachAbsentYesterday_AndPackageNoPrice()
    {
        var (classA, classB, memberA, memberB, _) = await SeedAsync();
        var tools = MakeTools();

        var absent = await tools.GetAbsentMembersAsync(CoachAId, classA, TimeHelper.NowVN().AddDays(-1).Date);
        Assert.That(absent, Does.Contain("Võ Sinh C"), "Võ sinh C hôm qua không điểm danh phải nằm trong danh sách vắng.");
        Assert.That(absent, Does.Not.Contain("Võ Sinh A"), "Võ sinh A hôm qua đã có điểm danh.");

        var absentWrongClass = await tools.GetAbsentMembersAsync(CoachAId, classB, TimeHelper.NowVN().AddDays(-1).Date);
        Assert.That(absentWrongClass, Does.Contain("không được phân công"));

        var future = await tools.GetAbsentMembersAsync(CoachAId, classA, TimeHelper.NowVN().AddDays(2).Date);
        Assert.That(future, Does.Contain("tương lai"));

        var own = await tools.GetMemberPackageStatusForCoachAsync(CoachAId, memberA);
        Assert.That(own, Does.Contain("còn 7/12 buổi"));
        Assert.That(own, Does.Not.Contain("900000"), "Tool dành cho Coach không được lộ giá tiền.");
        Assert.That(own, Does.Not.Contain("900.000"));

        var crossCoach = await tools.GetMemberPackageStatusForCoachAsync(CoachAId, memberB);
        Assert.That(crossCoach, Does.Contain("không thuộc lớp"));

        var profile = await tools.GetCoachOwnProfileAsync(CoachAId);
        Assert.That(profile, Does.Contain("HLV A"));
    }

    [Test]
    public async Task Tools_ResolveCoachMemberByName_ScopedAndAmbiguous()
    {
        var (_, _, memberA, _, _) = await SeedAsync();
        var tools = MakeTools();

        var (resolved, _) = await tools.ResolveCoachMemberByNameAsync(CoachAId, "tiến độ của Võ Sinh A thế nào?");
        Assert.That(resolved, Is.EqualTo(memberA));

        // Tên của võ sinh lớp coach B không resolve được trong phạm vi coach A.
        var (cross, crossNote) = await tools.ResolveCoachMemberByNameAsync(CoachAId, "tiến độ của Võ Sinh B thế nào?");
        Assert.That(cross, Is.Null);
        Assert.That(crossNote, Is.Not.Null.And.Contains("không thuộc lớp").Or.Contains("Không tìm thấy"));
    }

    [Test]
    public async Task AuditLog_WritesMetadataWithoutQuestionContent()
    {
        var db = new AppDbContext(_options);
        var audit = new AiAuditLogService(db, NullLogger<AiAuditLogService>.Instance);
        await audit.LogAsync(AiScope.Coach, AiIntentService.IntentCoachSchedule, "GetMyScheduleAsync", 3, false, true, null, 12);

        await using var verify = new AppDbContext(_options);
        var row = await verify.AiAuditLogs.AsNoTracking().SingleAsync();
        Assert.That(row.Scope, Is.EqualTo("coach"));
        Assert.That(row.Intent, Is.EqualTo(AiIntentService.IntentCoachSchedule));
        Assert.That(row.RecordCount, Is.EqualTo(3));
        Assert.That(row.Success, Is.True);
    }
}
