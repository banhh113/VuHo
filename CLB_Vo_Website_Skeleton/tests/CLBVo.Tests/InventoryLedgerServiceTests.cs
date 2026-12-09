using CLBVo.Data;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

[TestFixture]
public sealed class InventoryLedgerServiceTests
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
    public async Task AdjustInbound_UpdatesStockAndAppendsAuditableMovement()
    {
        var category = new ProductCategory { Name = "Đồ tập", IsActive = true };
        var product = new Product { Name = "Găng tay", Category = category, Stock = 4, Price = 100_000 };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await new InventoryLedgerService(_db).AdjustAsync(
            product.Id, InventoryMovementType.Inbound, 3, 70_000, "Nhà cung cấp A", "Nhập hàng", "staff-1", "Nhân viên");

        Assert.That(result.Succeeded, Is.True, result.Error);
        var movement = await _db.InventoryMovements.SingleAsync();
        Assert.That(product.Stock, Is.EqualTo(7));
        Assert.That(movement.Type, Is.EqualTo(InventoryMovementType.Inbound));
        Assert.That(movement.QuantityBefore, Is.EqualTo(4));
        Assert.That(movement.QuantityAfter, Is.EqualTo(7));
        Assert.That(movement.QuantityDelta, Is.EqualTo(3));
        Assert.That(movement.UnitCost, Is.EqualTo(70_000));
        Assert.That(movement.SupplierName, Is.EqualTo("Nhà cung cấp A"));
    }

    [Test]
    public async Task AdjustOutbound_RejectsNegativeStockWithoutWritingMovement()
    {
        var category = new ProductCategory { Name = "Đồ tập", IsActive = true };
        var product = new Product { Name = "Bao cát", Category = category, Stock = 2, Price = 500_000 };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await new InventoryLedgerService(_db).AdjustAsync(
            product.Id, InventoryMovementType.Outbound, -3, null, null, "Xuất dùng", "staff-1", "Nhân viên");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(product.Stock, Is.EqualTo(2));
        Assert.That(await _db.InventoryMovements.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task AdjustmentMovement_RecordsCorrectionAsAdjustment()
    {
        var category = new ProductCategory { Name = "Đồ tập", IsActive = true };
        var product = new Product { Name = "Băng quấn", Category = category, Stock = 10, Price = 30_000 };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await new InventoryLedgerService(_db).AdjustAsync(
            product.Id, InventoryMovementType.Adjustment, -2, null, null,
            "Kiểm kê phát hiện chênh lệch", "staff-1", "Nhân viên");

        Assert.That(result.Succeeded, Is.True, result.Error);
        var movement = await _db.InventoryMovements.SingleAsync();
        Assert.That(movement.Type, Is.EqualTo(InventoryMovementType.Adjustment));
        Assert.That(movement.QuantityBefore, Is.EqualTo(10));
        Assert.That(movement.QuantityAfter, Is.EqualTo(8));
    }
}
