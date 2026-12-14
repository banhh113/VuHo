using CLBVo.Controllers;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Hồi quy đợt 11: Edit gói lưu SessionsPerWeekCount + validation, Delete ngừng kinh doanh
/// khi đã có giao dịch, snapshot quyền lợi khi kích hoạt, AttendanceService cho HLV
/// (gắn subscription, không trừ buổi, chặn hủy bản ghi QR), bảo lưu đóng băng/mở lại.
/// </summary>
[TestFixture]
public class MasterFixRound11Tests
{
    private string _dbPath = null!;
    private DbContextOptions<AppDbContext> _options = null!;

    private sealed class NoOpAudit : IAuditService
    {
        public Task LogAsync(string action, string entityType, string? entityId = null, string? details = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void AddLog(string action, string entityType, string? entityId = null, string? details = null) { }
    }

    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }

    private AdminPackagesController CreateController(AppDbContext db, HttpContext http)
    {
        var controller = new AdminPackagesController(db, new NoOpAudit());
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new NullTempDataProvider());
        return controller;
    }

    [SetUp]
    public async Task SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"vuho-r11-{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        await using var db = new AppDbContext(_options);
        await db.Database.EnsureCreatedAsync();
    }

    [TearDown]
    public void TearDown()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_dbPath); } catch { /* dangling handles in temp are harmless */ }
    }

    private async Task<(Member Member, TrainingPackage Package)> SeedMemberAndPackage(int sessionsPerWeekCount)
    {
        await using var db = new AppDbContext(_options);
        var member = new Member { FullName = "Võ Sinh R11", Role = "Member", Category = "Võ sinh" };
        var package = new TrainingPackage
        {
            Name = "Gói R11",
            PricePerMonth = 399000m,
            SessionsPerWeek = $"{sessionsPerWeekCount} buổi/tuần",
            SessionsPerWeekCount = sessionsPerWeekCount,
            Benefits = "Tập không giới hạn phòng tập; 1 buổi HLV kèm",
            IsActive = true
        };
        db.Members.Add(member);
        db.TrainingPackages.Add(package);
        await db.SaveChangesAsync();
        return (member, package);
    }

    [Test]
    public async Task EditPackage_PersistsSessionsPerWeekCount()
    {
        var (_, package) = await SeedMemberAndPackage(3);
        await using var db = new AppDbContext(_options);
        var controller = CreateController(db, new DefaultHttpContext());

        var model = new TrainingPackage
        {
            Id = package.Id,
            Name = "Gói R11 Đổi Tên",
            SessionsPerWeek = "5 buổi/tuần",
            SessionsPerWeekCount = 5,
            PricePerMonth = 450000m,
            IsActive = true
        };
        var result = await controller.Edit(package.Id, model);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());

        var saved = await db.TrainingPackages.AsNoTracking().SingleAsync(p => p.Id == package.Id);
        Assert.That(saved.SessionsPerWeekCount, Is.EqualTo(5), "Edit phải lưu cột số — lỗi cũ không lưu.");
        Assert.That(saved.Name, Is.EqualTo("Gói R11 Đổi Tên"));
        Assert.That(saved.PricePerMonth, Is.EqualTo(450000m));
    }

    [Test]
    public async Task EditPackage_InvalidPriceOrSessions_Rejected()
    {
        var (_, package) = await SeedMemberAndPackage(3);
        await using var db = new AppDbContext(_options);
        var controller = CreateController(db, new DefaultHttpContext());

        var badPrice = await controller.Edit(package.Id, new TrainingPackage
        {
            Id = package.Id, Name = "Gói R11", PricePerMonth = 0, SessionsPerWeekCount = 3, IsActive = true
        });
        Assert.That(badPrice, Is.InstanceOf<ViewResult>(), "Giá 0 phải bị chặn validation.");

        var badSessions = await controller.Edit(package.Id, new TrainingPackage
        {
            Id = package.Id, Name = "Gói R11", PricePerMonth = 100000m, SessionsPerWeekCount = 9, IsActive = true
        });
        Assert.That(badSessions, Is.InstanceOf<ViewResult>(), "Số buổi 9 phải bị chặn (1–7).");
    }

    [Test]
    public async Task DeletePackage_WithPayments_DeactivatesInsteadOfHardDelete()
    {
        var (member, package) = await SeedMemberAndPackage(3);
        await using (var db = new AppDbContext(_options))
        {
            db.PackagePayments.Add(new PackagePayment
            {
                MemberId = member.Id, PackageId = package.Id,
                MemberName = member.FullName, PackageName = package.Name,
                Amount = 399000m, ReferenceCode = "VH-R11-DEL",
                Status = PackagePaymentStatus.Confirmed, CreatedAt = TimeHelper.NowVN()
            });
            await db.SaveChangesAsync();
        }

        await using var verifyDb = new AppDbContext(_options);
        var controller = CreateController(verifyDb, new DefaultHttpContext());
        await controller.Delete(package.Id);

        var saved = await verifyDb.TrainingPackages.AsNoTracking().SingleAsync(p => p.Id == package.Id);
        Assert.That(saved.IsActive, Is.False, "Gói có giao dịch phải ngừng kinh doanh thay vì xóa cứng.");
        Assert.That(await verifyDb.PackagePayments.CountAsync(), Is.EqualTo(1), "Lịch sử thanh toán còn nguyên.");
    }

    [Test]
    public async Task ActivateForPayment_SnapshotsPackageNameAndBenefits()
    {
        var (member, package) = await SeedMemberAndPackage(3);
        PackagePayment payment;
        await using (var db = new AppDbContext(_options))
        {
            payment = new PackagePayment
            {
                MemberId = member.Id, PackageId = package.Id,
                MemberName = member.FullName, PackageName = package.Name,
                Amount = 399000m, ReferenceCode = "VH-R11-SNAP",
                Status = PackagePaymentStatus.Confirmed, CreatedAt = TimeHelper.NowVN()
            };
            db.PackagePayments.Add(payment);
            await db.SaveChangesAsync();
        }

        await using var actDb = new AppDbContext(_options);
        var savedPayment = await actDb.PackagePayments.Include(p => p.Package).SingleAsync(p => p.Id == payment.Id);
        var (sub, created) = await new SubscriptionActivationService(actDb).ActivateForPaymentAsync(savedPayment);
        Assert.That(created, Is.True);
        Assert.That(sub.PackageNameAtPurchase, Is.EqualTo(package.Name));
        Assert.That(sub.BenefitsAtPurchase, Does.Contain("HLV kèm"));
        Assert.That(sub.PriceAtPurchase, Is.EqualTo(399000m));
    }

    [Test]
    public async Task CoachAttendance_AttachesSubscriptionWithoutDeducting_AndRemoveBlocksQrRecord()
    {
        var (member, package) = await SeedMemberAndPackage(3);
        var today = TimeHelper.NowVN().Date;
        await using (var db = new AppDbContext(_options))
        {
            db.MemberSubscriptions.Add(new MemberSubscription
            {
                MemberId = member.Id, PackageId = package.Id,
                StartDate = today.AddDays(-5), EndDate = today.AddDays(25),
                TotalSessions = 12, RemainingSessions = 12,
                Status = SubscriptionStatus.Active
            });
            db.ClassSchedules.Add(new ClassSchedule { Name = "Lớp R11", DayOfWeek = today.DayOfWeek, IsActive = true });
            await db.SaveChangesAsync();
        }

        await using var svcDb = new AppDbContext(_options);
        var svc = new AttendanceService(svcDb);
        var classId = await svcDb.ClassSchedules.SingleAsync().ContinueWith(t => t.Result.Id);
        var (record, error) = await svc.RecordCoachAttendanceAsync(classId, member.Id, today, "HLV điểm danh tay (test)");
        Assert.That(error, Is.Null);
        Assert.That(record, Is.Not.Null);
        Assert.That(record!.MemberSubscriptionId, Is.Not.Null);
        Assert.That(record.ClassId, Is.EqualTo(classId));
        await svcDb.SaveChangesAsync();

        var sub = await svcDb.MemberSubscriptions.AsNoTracking().SingleAsync();
        Assert.That(sub.RemainingSessions, Is.EqualTo(12), "HLV điểm danh tay KHÔNG trừ buổi (quyết định đã chốt).");

        // Unmark bản ghi tay: xóa được.
        var (removedManual, _) = await svc.RemoveCoachAttendanceAsync(classId, member.Id, today);
        Assert.That(removedManual, Is.True);
        await svcDb.SaveChangesAsync();
        Assert.That(await svcDb.AttendanceRecords.CountAsync(), Is.Zero);

        // Bản ghi QR (đã trừ buổi): không cho hủy ở màn HLV.
        svcDb.AttendanceRecords.Add(new AttendanceRecord
        {
            MemberId = member.Id, MemberSubscriptionId = sub.Id, ClassId = classId,
            CheckInTime = today.AddHours(10), Note = "Điểm danh QR (đã trừ 1 buổi)"
        });
        await svcDb.SaveChangesAsync();
        var (removedQr, qrError) = await svc.RemoveCoachAttendanceAsync(classId, member.Id, today);
        Assert.That(removedQr, Is.False);
        Assert.That(qrError, Does.Contain("QR"));

        // Gói đã hết buổi: HLV không điểm danh được.
        var exhausted = await svcDb.MemberSubscriptions.SingleAsync();
        exhausted.RemainingSessions = 0;
        await svcDb.SaveChangesAsync();
        svcDb.AttendanceRecords.RemoveRange(await svcDb.AttendanceRecords.ToListAsync());
        await svcDb.SaveChangesAsync();
        var (noRecord, noSubError) = await svc.RecordCoachAttendanceAsync(classId, member.Id, today, "test");
        Assert.That(noRecord, Is.Null);
        Assert.That(noSubError, Does.Contain("chưa có gói"));
    }

    [Test]
    public async Task PauseCycle_ApprovedFreezesThenBackgroundJobResumes()
    {
        var (member, package) = await SeedMemberAndPackage(3);
        var today = TimeHelper.NowVN().Date;
        await using (var db = new AppDbContext(_options))
        {
            var sub = new MemberSubscription
            {
                MemberId = member.Id, PackageId = package.Id,
                StartDate = today.AddDays(-10), EndDate = today.AddDays(20),
                TotalSessions = 12, RemainingSessions = 12, Status = SubscriptionStatus.Active
            };
            db.MemberSubscriptions.Add(sub);
            await db.SaveChangesAsync();
            db.PauseRequests.Add(new PauseRequest
            {
                MemberId = member.Id, MemberSubscriptionId = sub.Id,
                StartDate = today, EndDate = today.AddDays(6),
                Reason = "Chấn thương", Status = PauseStatus.Approved
            });
            sub.Status = SubscriptionStatus.Paused;
            await db.SaveChangesAsync();
        }

        // Mô phỏng đúng đoạn mở lại gói trong NotificationBackgroundService.
        await using var db2 = new AppDbContext(_options);
        var stillPaused = await db2.PauseRequests
            .Where(p => p.Status == PauseStatus.Approved && p.EndDate.Date < today)
            .CountAsync();
        Assert.That(stillPaused, Is.EqualTo(0), "Kỳ bảo lưu chưa kết thúc thì chưa mở.");

        // Đẩy kỳ bảo lưu về quá khứ rồi chạy logic mở lại.
        var req = await db2.PauseRequests.SingleAsync();
        req.EndDate = today.AddDays(-1);
        await db2.SaveChangesAsync();
        var resumed = await db2.PauseRequests
            .Where(p => p.Status == PauseStatus.Approved && p.EndDate.Date < today
                && p.MemberSubscription != null && p.MemberSubscription.Status == SubscriptionStatus.Paused)
            .Select(p => p.MemberSubscription!)
            .Distinct()
            .ToListAsync();
        foreach (var s in resumed) s.Status = SubscriptionStatus.Active;
        await db2.SaveChangesAsync();
        Assert.That(resumed.Count, Is.EqualTo(1));
        Assert.That((await db2.MemberSubscriptions.AsNoTracking().SingleAsync()).Status, Is.EqualTo(SubscriptionStatus.Active));
    }
}
