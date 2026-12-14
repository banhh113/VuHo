using CLBVo.Data;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

[TestFixture]
public sealed class OrderStatusServiceTests
{
    private SqliteConnection _connection = null!;
    private AppDbContext _db = null!;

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
    }

    [TearDown]
    public async Task TearDown()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task CancelPendingOrder_RestoresStockOnceAndReleasesDiscount()
    {
        var product = await CreateProductAsync(5);
        var order = await CreatePendingOrderAsync(product, 2);
        var code = new DiscountCode
        {
            Code = "ONEUSE",
            Name = "Mã kiểm thử",
            Type = DiscountType.FixedAmount,
            Value = 1_000,
            StartsAt = DateTime.Now.AddDays(-1),
            EndsAt = DateTime.Now.AddDays(1),
            IsActive = true,
            CreatedByUserId = "admin",
            CreatedAt = DateTime.Now
        };
        _db.DiscountCodes.Add(code);
        await _db.SaveChangesAsync();
        _db.DiscountRedemptions.Add(new DiscountRedemption
        {
            DiscountCodeId = code.Id,
            OrderId = order.Id,
            RedeemedByUserId = "member-1",
            CodeSnapshot = code.Code,
            DiscountAmount = 1_000,
            Status = DiscountRedemptionStatus.Reserved,
            ReservedAt = DateTime.Now
        });
        await _db.SaveChangesAsync();

        var first = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Cancelled);
        var second = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Cancelled);

        Assert.That(first, Is.EqualTo(OrderStatusUpdateResult.Updated));
        Assert.That(second, Is.EqualTo(OrderStatusUpdateResult.AlreadyCancelled));
        Assert.That(await _db.Products.Where(item => item.Id == product.Id).Select(item => item.Stock).SingleAsync(), Is.EqualTo(5));
        Assert.That(await _db.InventoryMovements.CountAsync(), Is.EqualTo(1));
        var redemption = await _db.DiscountRedemptions.SingleAsync();
        Assert.That(redemption.Status, Is.EqualTo(DiscountRedemptionStatus.Released));
        Assert.That(redemption.ReversedAt, Is.Not.Null);
    }

    [Test]
    public async Task PaymentConfirmation_RedeemsDiscountAndPreventsCancelWithoutRefund()
    {
        var product = await CreateProductAsync(5);
        var order = await CreatePendingOrderAsync(product, 1);
        var code = new DiscountCode
        {
            Code = "PAID",
            Name = "Mã đã thanh toán",
            Type = DiscountType.FixedAmount,
            Value = 1_000,
            StartsAt = DateTime.Now.AddDays(-1),
            EndsAt = DateTime.Now.AddDays(1),
            IsActive = true,
            CreatedByUserId = "admin",
            CreatedAt = DateTime.Now
        };
        _db.DiscountCodes.Add(code);
        await _db.SaveChangesAsync();
        _db.DiscountRedemptions.Add(new DiscountRedemption
        {
            DiscountCodeId = code.Id,
            OrderId = order.Id,
            RedeemedByUserId = "member-1",
            CodeSnapshot = code.Code,
            DiscountAmount = 1_000,
            Status = DiscountRedemptionStatus.Reserved,
            ReservedAt = DateTime.Now
        });
        await _db.SaveChangesAsync();

        var paid = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Paid);
        var cancelPaid = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Cancelled);

        Assert.That(paid, Is.EqualTo(OrderStatusUpdateResult.Updated));
        Assert.That(cancelPaid, Is.EqualTo(OrderStatusUpdateResult.InvalidTransition));
        var savedOrder = await _db.Orders.AsNoTracking().SingleAsync(item => item.Id == order.Id);
        Assert.That(savedOrder.Status, Is.EqualTo(OrderStatus.Paid));
        Assert.That(savedOrder.PaidAt, Is.Not.Null);
        Assert.That(await _db.Products.Where(item => item.Id == product.Id).Select(item => item.Stock).SingleAsync(), Is.EqualTo(4));
        Assert.That(await _db.InventoryMovements.CountAsync(), Is.Zero);
        Assert.That((await _db.DiscountRedemptions.SingleAsync()).Status, Is.EqualTo(DiscountRedemptionStatus.Redeemed));
    }

    [Test]
    public async Task PaidLinkedOrder_ActivatesSubscriptionAndIsIdempotent()
    {
        // AUD-01 đường thứ hai: Admin đánh dấu đơn liên kết là Paid phải đồng bộ
        // payment Confirmed VÀ kích hoạt gói đúng số buổi, lặp lại không tạo gói 2.
        _db.Members.Add(new Member { FullName = "Võ Sinh Đơn", Role = "Member", Category = "Võ sinh" });
        _db.TrainingPackages.Add(new TrainingPackage
        {
            Name = "Gói Qua Đơn",
            PricePerMonth = 500000m,
            SessionsPerWeekCount = 3,
            IsActive = true
        });
        await _db.SaveChangesAsync();
        var member = await _db.Members.SingleAsync();
        var package = await _db.TrainingPackages.SingleAsync();
        var order = new Order
        {
            CreatedByUserId = "member-1",
            MemberId = member.Id,
            Status = OrderStatus.Pending,
            TotalAmount = 500000m,
            SubtotalAmount = 500000m
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        var payment = new PackagePayment
        {
            MemberId = member.Id,
            PackageId = package.Id,
            LinkedOrderId = order.Id,
            MemberName = member.FullName,
            PackageName = package.Name,
            Amount = 500000m,
            ReferenceCode = "TT-ORDER-1",
            Status = PackagePaymentStatus.AwaitingReview,
            CreatedAt = DateTime.Now
        };
        _db.PackagePayments.Add(payment);
        await _db.SaveChangesAsync();

        var paid = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Paid, syncPackagePayment: true);
        var paidAgain = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Paid, syncPackagePayment: true);

        Assert.That(paid, Is.EqualTo(OrderStatusUpdateResult.Updated));
        Assert.That(paidAgain, Is.EqualTo(OrderStatusUpdateResult.Updated));
        var savedPayment = await _db.PackagePayments.AsNoTracking().SingleAsync(p => p.Id == payment.Id);
        Assert.That(savedPayment.Status, Is.EqualTo(PackagePaymentStatus.Confirmed));
        var subs = await _db.MemberSubscriptions.AsNoTracking()
            .Where(s => s.SourcePaymentId == payment.Id).ToListAsync();
        Assert.That(subs.Count, Is.EqualTo(1), "Chạy lại không được tạo gói thứ hai.");
        Assert.That(subs[0].TotalSessions, Is.EqualTo(12));
        Assert.That(subs[0].RemainingSessions, Is.EqualTo(12));
        Assert.That(subs[0].Status, Is.EqualTo(SubscriptionStatus.Active));
    }

    [Test]
    public async Task PaidLinkedOrder_UnstandardizedPackage_RollsBackAndReturnsPackageNotStandardized()
    {
        _db.Members.Add(new Member { FullName = "Võ Sinh Đơn 2", Role = "Member", Category = "Võ sinh" });
        _db.TrainingPackages.Add(new TrainingPackage
        {
            Name = "Gói Mơ Hồ",
            PricePerMonth = 500000m,
            SessionsPerWeek = "tập tự do",
            SessionsPerWeekCount = null,
            IsActive = true
        });
        await _db.SaveChangesAsync();
        var member = await _db.Members.SingleAsync();
        var package = await _db.TrainingPackages.SingleAsync();
        var order = new Order
        {
            CreatedByUserId = "member-1",
            MemberId = member.Id,
            Status = OrderStatus.Pending,
            TotalAmount = 500000m,
            SubtotalAmount = 500000m
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        var payment = new PackagePayment
        {
            MemberId = member.Id,
            PackageId = package.Id,
            LinkedOrderId = order.Id,
            MemberName = member.FullName,
            PackageName = package.Name,
            Amount = 500000m,
            ReferenceCode = "TT-ORDER-2",
            Status = PackagePaymentStatus.AwaitingReview,
            CreatedAt = DateTime.Now
        };
        _db.PackagePayments.Add(payment);
        await _db.SaveChangesAsync();

        var result = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Paid, syncPackagePayment: true);

        Assert.That(result, Is.EqualTo(OrderStatusUpdateResult.PackageNotStandardized));
        // Rollback toàn bộ: đơn không sang Paid, payment không Confirmed, 0 subscription.
        var savedOrder = await _db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
        Assert.That(savedOrder.Status, Is.EqualTo(OrderStatus.Pending));
        var savedPayment = await _db.PackagePayments.AsNoTracking().SingleAsync(p => p.Id == payment.Id);
        Assert.That(savedPayment.Status, Is.EqualTo(PackagePaymentStatus.AwaitingReview));
        Assert.That(await _db.MemberSubscriptions.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task PaidLinkedOrder_PreConfirmedPaymentWithoutSubscription_StillActivates()
    {
        // AUD-01 vòng 2 (Probe C): payment legacy đã Confirmed sẵn nhưng chưa có
        // subscription (trước đợt master fix) — đơn sang Paid vẫn phải kích hoạt.
        _db.Members.Add(new Member { FullName = "Võ Sinh Đơn Cũ", Role = "Member", Category = "Võ sinh" });
        _db.TrainingPackages.Add(new TrainingPackage
        {
            Name = "Gói Legacy",
            PricePerMonth = 500000m,
            SessionsPerWeekCount = 2,
            IsActive = true
        });
        await _db.SaveChangesAsync();
        var member = await _db.Members.SingleAsync();
        var package = await _db.TrainingPackages.SingleAsync();
        var order = new Order
        {
            CreatedByUserId = "member-1",
            MemberId = member.Id,
            Status = OrderStatus.Pending,
            TotalAmount = 500000m,
            SubtotalAmount = 500000m
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        var payment = new PackagePayment
        {
            MemberId = member.Id,
            PackageId = package.Id,
            LinkedOrderId = order.Id,
            MemberName = member.FullName,
            PackageName = package.Name,
            Amount = 500000m,
            ReferenceCode = "TT-ORDER-3",
            Status = PackagePaymentStatus.Confirmed,
            CreatedAt = DateTime.Now
        };
        _db.PackagePayments.Add(payment);
        await _db.SaveChangesAsync();
        Assert.That(await _db.MemberSubscriptions.CountAsync(), Is.Zero, "Tiền đề: chưa có gói nào.");

        var result = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Paid, syncPackagePayment: true);
        var again = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Paid, syncPackagePayment: true);

        Assert.That(result, Is.EqualTo(OrderStatusUpdateResult.Updated));
        Assert.That(again, Is.EqualTo(OrderStatusUpdateResult.Updated));
        var subs = await _db.MemberSubscriptions.AsNoTracking()
            .Where(s => s.SourcePaymentId == payment.Id).ToListAsync();
        Assert.That(subs.Count, Is.EqualTo(1), "Payment Confirmed sẵn vẫn được kích hoạt đúng 1 lần.");
        Assert.That(subs[0].TotalSessions, Is.EqualTo(8));
        Assert.That(subs[0].Status, Is.EqualTo(SubscriptionStatus.Active));
    }

    [Test]
    public async Task PaidLinkedOrder_RefundedOrRefundRequestedPayment_IsBlocked()
    {
        // Vòng 3 (Probe P3): payment đã Refunded/RefundRequested bị đặt Paid không
        // được hồi sinh thành Confirmed + cấp gói mới; phải trả InvalidTransition.
        foreach (var blockedStatus in new[] { PackagePaymentStatus.Refunded, PackagePaymentStatus.RefundRequested })
        {
            _db.Members.Add(new Member { FullName = $"Võ Sinh {blockedStatus}", Role = "Member", Category = "Võ sinh" });
            _db.TrainingPackages.Add(new TrainingPackage
            {
                Name = $"Gói {blockedStatus}",
                PricePerMonth = 500000m,
                SessionsPerWeekCount = 3,
                IsActive = true
            });
            await _db.SaveChangesAsync();
            var member = await _db.Members.OrderByDescending(m => m.Id).FirstAsync();
            var package = await _db.TrainingPackages.OrderByDescending(p => p.Id).FirstAsync();
            var order = new Order
            {
                CreatedByUserId = "member-1",
                MemberId = member.Id,
                Status = OrderStatus.Pending,
                TotalAmount = 500000m,
                SubtotalAmount = 500000m
            };
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();
            var payment = new PackagePayment
            {
                MemberId = member.Id,
                PackageId = package.Id,
                LinkedOrderId = order.Id,
                MemberName = member.FullName,
                PackageName = package.Name,
                Amount = 500000m,
                ReferenceCode = $"TT-{blockedStatus}",
                Status = blockedStatus,
                CreatedAt = DateTime.Now
            };
            _db.PackagePayments.Add(payment);
            await _db.SaveChangesAsync();

            var result = await OrderStatusService.UpdateStatusAsync(_db, order.Id, OrderStatus.Paid, syncPackagePayment: true);

            Assert.That(result, Is.EqualTo(OrderStatusUpdateResult.InvalidTransition), $"Payment {blockedStatus} phải bị chặn.");
            var savedOrder = await _db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
            Assert.That(savedOrder.Status, Is.EqualTo(OrderStatus.Pending));
            var savedPayment = await _db.PackagePayments.AsNoTracking().SingleAsync(p => p.Id == payment.Id);
            Assert.That(savedPayment.Status, Is.EqualTo(blockedStatus), "Không hồi sinh payment đã hoàn/khiếu nại.");
            Assert.That(await _db.MemberSubscriptions.CountAsync(s => s.SourcePaymentId == payment.Id), Is.Zero);
        }
    }

    private async Task<Product> CreateProductAsync(int stock)
    {
        var product = new Product
        {
            Name = "Găng tập",
            Category = new ProductCategory { Name = "Đồ tập", IsActive = true },
            Stock = stock,
            Price = 50_000
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();
        return product;
    }

    private async Task<Order> CreatePendingOrderAsync(Product product, int quantity)
    {
        product.Stock -= quantity;
        await _db.SaveChangesAsync();
        var order = new Order
        {
            CreatedByUserId = "member-1",
            Status = OrderStatus.Pending,
            TotalAmount = product.Price * quantity,
            SubtotalAmount = product.Price * quantity,
            Items = new List<OrderItem>
            {
                new() { ProductId = product.Id, ProductName = product.Name, UnitPrice = product.Price, Quantity = quantity }
            }
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        return order;
    }
}
