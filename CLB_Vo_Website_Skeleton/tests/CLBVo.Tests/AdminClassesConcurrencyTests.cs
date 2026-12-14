using System.Collections.Concurrent;
using System.Security.Claims;
using CLBVo.Controllers;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels.AdminClasses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Kiểm thử đồng thời cho AdminClasses.Assign bằng SQLite (Serializable =
/// exclusive write lock của SQLite): nhiều request xếp vào lớp chỉ còn 1 chỗ
/// và cùng một võ sinh phải cho ra đúng 1 enrollment thành công.
/// Lưu ý: SQLite không có filtered unique index như SQL Server; lớp bảo vệ DB
/// chính thức vẫn là filtered unique index trên SQL Server (xem AppDbContext).
/// </summary>
[TestFixture]
public sealed class AdminClassesConcurrencyTests
{
    private sealed class FakeAudit : IAuditService
    {
        public Task LogAsync(string action, string entityType, string? entityId = null, string? details = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void AddLog(string action, string entityType, string? entityId = null, string? details = null)
        {
            // Fake cho test: bỏ qua, không ghi DB.
        }
    }

    private sealed class FakeNotifications : INotificationService
    {
        public Task NotifyPermissionHoldersAsync(string permissionKey, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyUserAsync(string userId, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MarkUrlAsReadAsync(string userId, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }

    private string _dbPath = null!;
    private DbContextOptions<AppDbContext> _options = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"clbvo-concurrency-{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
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

    private AdminClassesController MakeController()
    {
        var db = new AppDbContext(_options);
        var controller = new AdminClassesController(db, null!, new FakeAudit(), new FakeNotifications());
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Name, "admin@test") }, "Test"));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = user }
        };
        controller.TempData = new TempDataDictionary(
            controller.ControllerContext.HttpContext,
            new NullTempDataProvider());
        return controller;
    }

    private async Task<int> SeedAsync(int capacity, int memberCount)
    {
        await using var db = new AppDbContext(_options);
        db.ClassSchedules.Add(new ClassSchedule
        {
            Name = "Lớp đồng thời",
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeSpan(18, 0, 0),
            EndTime = new TimeSpan(19, 30, 0),
            CoachName = "HLV Test",
            Capacity = capacity,
            IsActive = true,
            Status = ClassStatus.Active
        });
        var pkg = new TrainingPackage { Name = "Gói test", PricePerMonth = 100000, IsActive = true };
        db.TrainingPackages.Add(pkg);
        await db.SaveChangesAsync();

        var now = TimeHelper.NowVN();
        for (var i = 1; i <= memberCount; i++)
        {
            var member = new Member { FullName = $"VS {i}", Role = "Member" };
            db.Members.Add(member);
            await db.SaveChangesAsync();
            db.MemberSubscriptions.Add(new MemberSubscription
            {
                MemberId = member.Id,
                PackageId = pkg.Id,
                StartDate = now.AddDays(-1),
                EndDate = now.AddDays(30),
                TotalSessions = 12,
                RemainingSessions = 12,
                PriceAtPurchase = 100000,
                Status = SubscriptionStatus.Active,
                CreatedAt = now
            });
            await db.SaveChangesAsync();
        }
        return db.ClassSchedules.Select(c => c.Id).First();
    }

    private async Task<List<int>> MemberIdsAsync()
    {
        await using var db = new AppDbContext(_options);
        return await db.Members.Select(m => m.Id).OrderBy(x => x).ToListAsync();
    }

    [Test]
    public async Task Assign_ConcurrentSameClassOneSeat_OnlyOneSucceeds()
    {
        var classId = await SeedAsync(capacity: 1, memberCount: 2);
        var memberIds = await MemberIdsAsync();
        var errors = new ConcurrentBag<Exception>();
        var results = new ConcurrentBag<IActionResult>();

        var tasks = memberIds.Select(memberId => Task.Run(async () =>
        {
            var controller = MakeController();
            try
            {
                var result = await controller.Assign(classId, new List<int> { memberId });
                results.Add(result);
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
            finally
            {
                await ((AppDbContext)controller.GetType()
                    .GetField("_db", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(controller)!).DisposeAsync();
            }
        })).ToArray();

        await Task.WhenAll(tasks);

        await using var db = new AppDbContext(_options);
        var activeCount = await db.ClassEnrollments.CountAsync(e => e.ClassId == classId && e.Status == "Active");
        Assert.That(activeCount, Is.EqualTo(1),
            $"Phải có đúng 1 enrollment Active (capacity=1), lỗi: {string.Join(" | ", errors.Select(e => e.GetType().Name + ": " + e.Message))}");
        Assert.That(errors.Count, Is.LessThanOrEqualTo(1),
            "Request thua phải được xử lý bằng thông điệp thân thiện, không lộ exception ra ngoài ở nhiều request.");
    }

    [Test]
    public async Task Assign_ConcurrentSameMember_OnlyOneEnrollment()
    {
        var classId = await SeedAsync(capacity: 10, memberCount: 1);
        var memberIds = await MemberIdsAsync();
        var memberId = memberIds[0];
        var errors = new ConcurrentBag<Exception>();

        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            var controller = MakeController();
            try
            {
                await controller.Assign(classId, new List<int> { memberId });
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
            finally
            {
                await ((AppDbContext)controller.GetType()
                    .GetField("_db", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(controller)!).DisposeAsync();
            }
        })).ToArray();

        await Task.WhenAll(tasks);

        await using var db = new AppDbContext(_options);
        var activeForMember = await db.ClassEnrollments
            .CountAsync(e => e.MemberId == memberId && e.Status == "Active");
        Assert.That(activeForMember, Is.EqualTo(1),
            $"Cùng một võ sinh chỉ được có 1 enrollment Active, các lỗi: {string.Join(" | ", errors.Select(e => e.GetType().Name + ": " + e.Message))}");
    }
}
