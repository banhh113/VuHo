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
