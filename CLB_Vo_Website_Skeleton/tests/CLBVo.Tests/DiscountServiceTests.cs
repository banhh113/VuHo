using CLBVo.Data;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

[TestFixture]
public sealed class DiscountServiceTests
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
    public async Task Quote_PercentageDiscount_RespectsMaximumAndOrderTotal()
    {
        var now = DateTime.Now;
        _db.DiscountCodes.Add(new DiscountCode
        {
            Code = "SPRING",
            Name = "Giảm 20 phần trăm",
            Type = DiscountType.Percentage,
            Value = 20,
            MinimumOrderAmount = 50_000,
            MaximumDiscountAmount = 10_000,
            StartsAt = now.AddDays(-1),
            EndsAt = now.AddDays(1),
            IsActive = true,
            CreatedByUserId = "admin",
            CreatedAt = now
        });
        await _db.SaveChangesAsync();

        var quote = await new DiscountService(_db).QuoteAsync(" spring ", 100_000, "member-1");

        Assert.That(quote.IsValid, Is.True);
        Assert.That(quote.DiscountAmount, Is.EqualTo(10_000));
        Assert.That(quote.FinalAmount, Is.EqualTo(90_000));
        Assert.That(quote.Code, Is.EqualTo("SPRING"));
    }

    [Test]
    public async Task Quote_RejectsExpiredOrBelowMinimumCode()
    {
        var now = DateTime.Now;
        _db.DiscountCodes.AddRange(
            new DiscountCode
            {
                Code = "OLD",
                Name = "Mã hết hạn",
                Type = DiscountType.FixedAmount,
                Value = 5_000,
                StartsAt = now.AddDays(-2),
                EndsAt = now.AddDays(-1),
                IsActive = true,
                CreatedByUserId = "admin",
                CreatedAt = now
            },
            new DiscountCode
            {
                Code = "MINIMUM",
                Name = "Mức đơn tối thiểu",
                Type = DiscountType.FixedAmount,
                Value = 5_000,
                MinimumOrderAmount = 100_000,
                StartsAt = now.AddDays(-1),
                EndsAt = now.AddDays(1),
                IsActive = true,
                CreatedByUserId = "admin",
                CreatedAt = now
            });
        await _db.SaveChangesAsync();

        var service = new DiscountService(_db);
        var expired = await service.QuoteAsync("OLD", 100_000, "member-1");
        var belowMinimum = await service.QuoteAsync("MINIMUM", 50_000, "member-1");

        Assert.That(expired.IsValid, Is.False);
        Assert.That(belowMinimum.IsValid, Is.False);
        Assert.That(belowMinimum.FinalAmount, Is.EqualTo(50_000));
    }
}
