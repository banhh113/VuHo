using System.Security.Claims;
using CLBVo.Controllers;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Vòng đời gói tập sau master fix (AUD-01/02/03/07):
/// - Kích hoạt từ PackagePayment đã xác nhận trong transaction, idempotent theo thanh toán.
/// - Tổng số buổi từ SessionsPerWeekCount (hoặc parse chuỗi rõ ràng), KHÔNG hardcode 12.
/// - Gói chưa chuẩn hoá thì chặn rõ ràng, không tự đặt quyền lợi.
/// - ExpireOverdueSubscriptionsAsync chốt Expired theo ngày/buổi, không đụng Paused/Cancelled.
/// Chạy trên SQLite tạm, không gọi network/DB production.
/// </summary>
[TestFixture]
public sealed class SubscriptionLifecycleTests
{
    private string _dbPath = null!;
    private DbContextOptions<AppDbContext> _options = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"clbvo-sub-{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_dbPath}").Options;
        await using var db = new AppDbContext(_options);
        await db.Database.EnsureCreatedAsync();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
            try { File.Delete(_dbPath + suffix); } catch { /* ignore */ }
    }

    private async Task<(Member Member, TrainingPackage Package, PackagePayment Payment)> SeedPaymentAsync(
        int? sessionsPerWeekCount, string? sessionsPerWeekText, PackagePaymentStatus status = PackagePaymentStatus.Confirmed)
    {
        await using var db = new AppDbContext(_options);
        var member = new Member { FullName = "Võ Sinh Test", Role = "Member", Category = "Võ sinh" };
        db.Members.Add(member);
        var package = new TrainingPackage
        {
            Name = "Gói Test",
            PricePerMonth = 500000m,
            SessionsPerWeek = sessionsPerWeekText,
            SessionsPerWeekCount = sessionsPerWeekCount,
            IsActive = true
        };
        db.TrainingPackages.Add(package);
        await db.SaveChangesAsync();
        var payment = new PackagePayment
        {
            MemberId = member.Id,
            PackageId = package.Id,
            PackageName = package.Name,
            Amount = 500000m,
            Status = status,
            ReferenceCode = "TT-TEST-" + Guid.NewGuid().ToString("N")[..8],
            CreatedAt = TimeHelper.NowVN()
        };
        db.PackagePayments.Add(payment);
        await db.SaveChangesAsync();
        return (member, package, payment);
    }

    [Test]
    public void ParseSessionsPerWeekCount_ClearFormsOnly()
    {
        Assert.That(SubscriptionActivationService.TryParseSessionsPerWeekCount("3 buổi/tuần"), Is.EqualTo(3));
        Assert.That(SubscriptionActivationService.TryParseSessionsPerWeekCount("2 buoi/tuan"), Is.EqualTo(2));
        Assert.That(SubscriptionActivationService.TryParseSessionsPerWeekCount("4 buổi mỗi tuần"), Is.EqualTo(4));
        Assert.That(SubscriptionActivationService.TryParseSessionsPerWeekCount("tập tự do"), Is.Null);
        Assert.That(SubscriptionActivationService.TryParseSessionsPerWeekCount(null), Is.Null);
        Assert.That(SubscriptionActivationService.TryParseSessionsPerWeekCount("12 buổi/tháng"), Is.Null,
            "Chuỗi theo tháng không được suy thành số buổi/tuần (tránh tự đặt quyền lợi).");
    }

    [Test]
    public async Task ActivateForPayment_CreatesSubscriptionWithRealSessions_Idempotent()
    {
        var (member, package, payment) = await SeedPaymentAsync(sessionsPerWeekCount: 3, sessionsPerWeekText: null);

        await using var db = new AppDbContext(_options);
        var svc = new SubscriptionActivationService(db);
        var tracked = await db.PackagePayments.Include(p => p.Member).SingleAsync(p => p.Id == payment.Id);

        var (sub1, created1) = await svc.ActivateForPaymentAsync(tracked);
        Assert.That(created1, Is.True);
        Assert.That(sub1.TotalSessions, Is.EqualTo(12), "3 buổi/tuần × 4 tuần × 1 tháng = 12.");
        Assert.That(sub1.RemainingSessions, Is.EqualTo(12));
        Assert.That(sub1.MemberId, Is.EqualTo(member.Id));
        Assert.That(sub1.PackageId, Is.EqualTo(package.Id));
        Assert.That(sub1.Status, Is.EqualTo(SubscriptionStatus.Active));
        await db.SaveChangesAsync();

        // Idempotent: gọi lại cùng thanh toán không tạo gói thứ hai.
        var (sub2, created2) = await svc.ActivateForPaymentAsync(tracked);
        Assert.That(created2, Is.False);
        Assert.That(sub2.Id, Is.EqualTo(sub1.Id));
        Assert.That(await db.MemberSubscriptions.CountAsync(s => s.SourcePaymentId == payment.Id), Is.EqualTo(1));
    }

    [Test]
    public async Task ActivateForPayment_ParsesDisplayString_WhenCountMissing()
    {
        var (_, _, payment) = await SeedPaymentAsync(sessionsPerWeekCount: null, sessionsPerWeekText: "2 buổi/tuần");
        await using var db = new AppDbContext(_options);
        var svc = new SubscriptionActivationService(db);
        var tracked = await db.PackagePayments.SingleAsync(p => p.Id == payment.Id);
        var (sub, created) = await svc.ActivateForPaymentAsync(tracked);
        Assert.That(created, Is.True);
        Assert.That(sub.TotalSessions, Is.EqualTo(8));
    }

    [Test]
    public async Task ActivateForPayment_UnstandardizedPackage_ThrowsClearError()
    {
        var (_, _, payment) = await SeedPaymentAsync(sessionsPerWeekCount: null, sessionsPerWeekText: "tập tự do");
        await using var db = new AppDbContext(_options);
        var svc = new SubscriptionActivationService(db);
        var tracked = await db.PackagePayments.SingleAsync(p => p.Id == payment.Id);
        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await svc.ActivateForPaymentAsync(tracked));
        Assert.That(ex!.Message, Does.Contain("chưa có số buổi"));
        Assert.That(await db.MemberSubscriptions.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task ActivateForPayment_NotConfirmed_Throws()
    {
        var (_, _, payment) = await SeedPaymentAsync(3, null, PackagePaymentStatus.AwaitingReview);
        await using var db = new AppDbContext(_options);
        var svc = new SubscriptionActivationService(db);
        var tracked = await db.PackagePayments.SingleAsync(p => p.Id == payment.Id);
        Assert.ThrowsAsync<InvalidOperationException>(async () => await svc.ActivateForPaymentAsync(tracked));
    }

    [Test]
    public async Task ExpireOverdue_ClosesByDateAndSessions_SkipsPausedCancelled()
    {
        var (member, package, _) = await SeedPaymentAsync(3, null, PackagePaymentStatus.Confirmed);
        await using var db = new AppDbContext(_options);
        var today = TimeHelper.NowVN().Date;
        db.MemberSubscriptions.AddRange(
            new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today.AddDays(-40), EndDate = today.AddDays(-1), TotalSessions = 12, RemainingSessions = 5, Status = SubscriptionStatus.Active },
            new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today.AddDays(-10), EndDate = today.AddDays(20), TotalSessions = 12, RemainingSessions = 0, Status = SubscriptionStatus.Active },
            new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today.AddDays(-40), EndDate = today.AddDays(-1), TotalSessions = 12, RemainingSessions = 5, Status = SubscriptionStatus.Paused },
            new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today.AddDays(-40), EndDate = today.AddDays(-1), TotalSessions = 12, RemainingSessions = 5, Status = SubscriptionStatus.Cancelled },
            new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today.AddDays(-5), EndDate = today.AddDays(25), TotalSessions = 12, RemainingSessions = 12, Status = SubscriptionStatus.Active });
        await db.SaveChangesAsync();

        var svc = new SubscriptionActivationService(db);
        var closed = await svc.ExpireOverdueSubscriptionsAsync(today);
        Assert.That(closed, Is.EqualTo(2), "Chỉ 2 gói Active quá hạn/hết buổi bị chốt.");

        var statuses = await db.MemberSubscriptions.AsNoTracking().OrderBy(s => s.Id).Select(s => s.Status).ToListAsync();
        Assert.That(statuses, Is.EqualTo(new[]
        {
            SubscriptionStatus.Expired, SubscriptionStatus.Expired,
            SubscriptionStatus.Paused, SubscriptionStatus.Cancelled,
            SubscriptionStatus.Active
        }));

        // Chạy lại: idempotent, không chốt thêm.
        Assert.That(await svc.ExpireOverdueSubscriptionsAsync(today), Is.EqualTo(0));
    }

    [Test]
    public async Task ExpireOverdue_SkipsFutureRenewal_Subs()
    {
        // AUD-07 hồi quy: gói nối tiếp bắt đầu tương lai dù RemainingSessions<=0
        // (dữ liệu legacy) cũng không được chốt Expired sớm.
        var (member, package, _) = await SeedPaymentAsync(3, null, PackagePaymentStatus.Confirmed);
        await using var db = new AppDbContext(_options);
        var today = TimeHelper.NowVN().Date;
        db.MemberSubscriptions.AddRange(
            new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today.AddDays(10), EndDate = today.AddDays(40), TotalSessions = 12, RemainingSessions = 0, Status = SubscriptionStatus.Active },
            new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today.AddDays(1), EndDate = today.AddDays(-1), TotalSessions = 12, RemainingSessions = 12, Status = SubscriptionStatus.Active });
        await db.SaveChangesAsync();

        var svc = new SubscriptionActivationService(db);
        var closed = await svc.ExpireOverdueSubscriptionsAsync(today);

        Assert.That(closed, Is.EqualTo(0), "Gói tương lai không bị chốt sớm.");
        var statuses = await db.MemberSubscriptions.AsNoTracking().OrderBy(s => s.Id).Select(s => s.Status).ToListAsync();
        Assert.That(statuses, Is.EqualTo(new[] { SubscriptionStatus.Active, SubscriptionStatus.Active }));
    }

    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }

    private sealed class NoOpEmail : IEmailService
    {
        public Task SendEmailAsync(string recipientEmail, string subject, string body, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class NoOpAudit : IAuditService
    {
        public Task LogAsync(string action, string entityType, string? entityId = null, string? details = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
        public void AddLog(string action, string entityType, string? entityId = null, string? details = null) { }
    }

    private sealed class NoOpNotifications : INotificationService
    {
        public Task NotifyPermissionHoldersAsync(string permissionKey, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyUserAsync(string userId, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MarkUrlAsReadAsync(string userId, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private async Task ApproveRefundAsync(int paymentId)
    {
        await using var db = new AppDbContext(_options);
        var controller = new AdminPaymentsController(db, new NoOpEmail(), new NoOpAudit(), new NoOpNotifications());
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "admin-test"),
                new Claim(ClaimTypes.Name, "admin@test.local")
            }, "Test"))
        };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new NullTempDataProvider());
        await controller.ApproveRefund(paymentId, "Hoàn tiền kiểm thử");
    }

    [Test]
    public async Task ApproveRefund_SourcePaused_DoesNotCancelOtherActiveSubscription()
    {
        // AUD-01 vòng 2: gói nguồn theo SourcePaymentId đã Paused (không còn Active)
        // thì refund KHÔNG được fallback heuristic hủy nhầm gói Active khác.
        var (member, package, payment) = await SeedPaymentAsync(3, null, PackagePaymentStatus.RefundRequested);
        await using (var db = new AppDbContext(_options))
        {
            var today = TimeHelper.NowVN().Date;
            var savedPayment = await db.PackagePayments.SingleAsync(p => p.Id == payment.Id);
            db.MemberSubscriptions.AddRange(
                new MemberSubscription { MemberId = member.Id, PackageId = package.Id, SourcePaymentId = savedPayment.Id, StartDate = today, EndDate = today.AddMonths(1), TotalSessions = 12, RemainingSessions = 12, Status = SubscriptionStatus.Paused, CreatedAt = savedPayment.CreatedAt },
                new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today, EndDate = today.AddMonths(1), TotalSessions = 12, RemainingSessions = 12, Status = SubscriptionStatus.Active, CreatedAt = savedPayment.CreatedAt.AddDays(1) });
            await db.SaveChangesAsync();
        }

        await ApproveRefundAsync(payment.Id);

        await using var verify = new AppDbContext(_options);
        var saved = await verify.PackagePayments.AsNoTracking().SingleAsync(p => p.Id == payment.Id);
        Assert.That(saved.Status, Is.EqualTo(PackagePaymentStatus.Refunded));
        var subs = await verify.MemberSubscriptions.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        Assert.That(subs[0].Status, Is.EqualTo(SubscriptionStatus.Paused), "Gói nguồn Paused giữ nguyên.");
        Assert.That(subs[1].Status, Is.EqualTo(SubscriptionStatus.Active), "Gói Active khác không bị hủy nhầm.");
    }

    [Test]
    public async Task ApproveRefund_SourceActive_CancelsExactlyThatSubscription()
    {
        var (member, package, payment) = await SeedPaymentAsync(3, null, PackagePaymentStatus.RefundRequested);
        await using (var db = new AppDbContext(_options))
        {
            var today = TimeHelper.NowVN().Date;
            var savedPayment = await db.PackagePayments.SingleAsync(p => p.Id == payment.Id);
            db.MemberSubscriptions.AddRange(
                new MemberSubscription { MemberId = member.Id, PackageId = package.Id, SourcePaymentId = savedPayment.Id, StartDate = today, EndDate = today.AddMonths(1), TotalSessions = 12, RemainingSessions = 12, Status = SubscriptionStatus.Active, CreatedAt = savedPayment.CreatedAt },
                new MemberSubscription { MemberId = member.Id, PackageId = package.Id, StartDate = today, EndDate = today.AddMonths(1), TotalSessions = 12, RemainingSessions = 6, Status = SubscriptionStatus.Active, CreatedAt = savedPayment.CreatedAt.AddDays(1) });
            await db.SaveChangesAsync();
        }

        await ApproveRefundAsync(payment.Id);

        await using var verify = new AppDbContext(_options);
        var subs = await verify.MemberSubscriptions.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        Assert.That(subs[0].Status, Is.EqualTo(SubscriptionStatus.Cancelled), "Đúng gói nguồn bị hủy.");
        Assert.That(subs[1].Status, Is.EqualTo(SubscriptionStatus.Active), "Gói khác giữ nguyên.");
    }

    [Test]
    public async Task ComputeTotalSessions_UsesRealWeeks()
    {
        Assert.That(SubscriptionActivationService.ComputeTotalSessions(2, 3), Is.EqualTo(24));
        Assert.That(SubscriptionActivationService.ComputeTotalSessions(4, 1), Is.EqualTo(16));
        Assert.That(SubscriptionActivationService.ComputeTotalSessions(3, 0), Is.EqualTo(12), "Số tháng <=0 được nâng lên 1 tháng.");
    }
}
