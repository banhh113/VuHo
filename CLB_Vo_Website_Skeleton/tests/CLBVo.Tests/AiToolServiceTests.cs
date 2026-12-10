using System.Security.Claims;
using CLBVo.Data;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Kiểm thử AiToolService trên SQLite in-memory:
/// - Member chỉ lấy dữ liệu của chính mình.
/// - Admin tổng hợp thấy toàn CLB (gói sắp hết hạn).
/// - Thống kê hội viên không đếm HLV/Trợ giảng/bản ghi đã xóa.
/// Không gọi Gemini/network: chỉ kiểm tra lớp tool truy vấn.
/// </summary>
[TestFixture]
public sealed class AiToolServiceTests
{
    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;
    private AiToolService _tools = null!;
    private int _memberAId;
    private int _memberBId;

    [SetUp]
    public async Task SetUp()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new AppDbContext(options);
        await _db.Database.EnsureCreatedAsync();

        var now = DateTime.Now;
        var memberA = new Member { FullName = "Nguyen Van A", Role = "HocVien", Category = "HocVien", UserId = "user-a", JoinDate = now.AddDays(-40) };
        var memberB = new Member { FullName = "Tran Thi B", Role = "HocVien", Category = "HocVien", UserId = "user-b", JoinDate = now.AddDays(-2) };
        var coach = new Member { FullName = "HLV C", Role = "HLV", Category = "HLV", UserId = "user-c", JoinDate = now };
        var deleted = new Member { FullName = "Da Xoa D", Role = "HocVien", Category = "HocVien", UserId = "user-d", JoinDate = now, IsDeleted = true };
        _db.Members.AddRange(memberA, memberB, coach, deleted);
        await _db.SaveChangesAsync();
        _memberAId = memberA.Id;
        _memberBId = memberB.Id;

        var pkg = new TrainingPackage { Name = "Goi Co Ban", PricePerMonth = 399_000, IsActive = true };
        _db.TrainingPackages.Add(pkg);
        await _db.SaveChangesAsync();

        _db.MemberSubscriptions.AddRange(
            new MemberSubscription
            {
                MemberId = _memberAId, PackageId = pkg.Id,
                StartDate = now.AddDays(-25), EndDate = now.AddDays(3),
                TotalSessions = 12, RemainingSessions = 5, PriceAtPurchase = 399_000,
                Status = SubscriptionStatus.Active
            },
            new MemberSubscription
            {
                MemberId = _memberBId, PackageId = pkg.Id,
                StartDate = now.AddDays(-5), EndDate = now.AddDays(25),
                TotalSessions = 12, RemainingSessions = 11, PriceAtPurchase = 399_000,
                Status = SubscriptionStatus.Active
            });
        _db.AttendanceRecords.AddRange(
            new AttendanceRecord { MemberId = _memberAId, CheckInTime = now.AddDays(-1) },
            new AttendanceRecord { MemberId = _memberAId, CheckInTime = now.AddDays(-3) },
            new AttendanceRecord { MemberId = _memberBId, CheckInTime = now.AddDays(-1) });
        await _db.SaveChangesAsync();

        _tools = new AiToolService(_db, new AllowAllRolePermissions());
    }

    [TearDown]
    public async Task TearDown()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task GetMySubscription_OnlyReturnsOwnData()
    {
        var text = await _tools.GetMySubscriptionAsync(_memberAId);

        Assert.That(text, Does.Contain("5 buổi"));
        Assert.That(text, Does.Not.Contain("11 buổi"));
        Assert.That(text, Does.Contain("sắp hết hạn"));
    }

    [Test]
    public async Task GetMyAttendance_OnlyOwnCount()
    {
        var text = await _tools.GetMyAttendanceAsync(_memberAId);

        Assert.That(text, Does.Contain("Số buổi điểm danh trong tháng này: 2"));
    }

    [Test]
    public async Task ExpiringSubscriptions_AdminSeesExpiringMember()
    {
        var text = await _tools.GetExpiringSubscriptionsAsync(7);

        Assert.That(text, Does.Contain("Nguyen Van A"));
        Assert.That(text, Does.Not.Contain("Tran Thi B"));
    }

    [Test]
    public async Task MemberStatistics_ExcludesCoachAndDeleted()
    {
        var text = await _tools.GetMemberStatisticsAsync();

        Assert.That(text, Does.Contain("Tổng hội viên (loại HLV/Trợ giảng): 2"));
    }

    [Test]
    public async Task PublicCatalog_ContainsActivePackage()
    {
        var text = await _tools.GetPublicCatalogAsync();

        Assert.That(text, Does.Contain("Goi Co Ban"));
    }

    public static string ExplainStatus() => AiToolService.ExplainSubscriptionStatus();

    /// <summary>Stub quyền: luôn cho phép — chỉ dùng để khởi tạo AiToolService trong test tool (không dùng ở StaffCanSeeInventory).</summary>
    private sealed class AllowAllRolePermissions : IRolePermissionService
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permissionKey, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<HashSet<string>> GetPermissionsAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default) => Task.FromResult(new HashSet<string>());
    }
}
