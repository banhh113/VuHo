using CLBVo.Controllers;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Trang chủ: mục "Lớp học đang hoạt động" chỉ lấy lớp Active, đếm đúng
/// enrollment Active và đánh dấu lớp học hôm nay theo giờ Việt Nam.
/// Dùng SQLite file tạm — không đụng DB thật.
/// </summary>
[TestFixture]
public sealed class HomeActiveClassesTests
{
    private string _dbPath = null!;
    private DbContextOptions<AppDbContext> _options = null!;

    [SetUp]
    public async Task SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"clbvo-home-{Guid.NewGuid():N}.db");
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        await using var db = new AppDbContext(_options);
        await db.Database.EnsureCreatedAsync();
        await SeedAsync(db);
    }

    [TearDown]
    public void TearDown()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
        {
            try { File.Delete(_dbPath + suffix); } catch { /* ignore */ }
        }
    }

    private async Task SeedAsync(AppDbContext db)
    {
        var todayVn = TimeHelper.NowVN().DayOfWeek;
        var otherDay = (DayOfWeek)(((int)todayVn + 1) % 7);

        var loc = new ClubLocation { Name = "Cơ sở 1", IsActive = true };
        db.ClubLocations.Add(loc);
        await db.SaveChangesAsync();

        var now = TimeHelper.NowVN();
        // Lớp hôm nay, còn chỗ (capacity 10, 2 Active + 1 Removed)
        var todayClass = new ClassSchedule
        {
            Name = "Boxing Nâng Cao", ClassCode = "BX01", Discipline = "Boxing",
            CoachName = "HLV A", DayOfWeek = todayVn,
            StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(19, 30, 0),
            ClubLocationId = loc.Id, Capacity = 10, IsActive = true, Status = "Active"
        };
        // Lớp hôm khác, đã đầy (capacity 1, 1 Active)
        var fullClass = new ClassSchedule
        {
            Name = "Kickboxing Cơ Bản", ClassCode = "KB02", Discipline = "Kickboxing",
            CoachName = "HLV B", DayOfWeek = otherDay,
            StartTime = new TimeSpan(19, 0, 0), EndTime = new TimeSpan(20, 30, 0),
            ClubLocationId = loc.Id, Capacity = 1, IsActive = true, Status = "Active"
        };
        // Lớp đã kết thúc — không được hiển thị
        var endedClass = new ClassSchedule
        {
            Name = "Lớp Cũ", DayOfWeek = todayVn,
            StartTime = new TimeSpan(7, 0, 0), EndTime = new TimeSpan(8, 0, 0),
            Capacity = 10, IsActive = true, Status = "Ended"
        };
        // Lớp tắt hiển thị — không được hiển thị
        var hiddenClass = new ClassSchedule
        {
            Name = "Lớp Ẩn", DayOfWeek = todayVn,
            StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(9, 0, 0),
            Capacity = 10, IsActive = false, Status = "Active"
        };
        db.ClassSchedules.AddRange(todayClass, fullClass, endedClass, hiddenClass);
        await db.SaveChangesAsync();

        for (var i = 0; i < 3; i++)
        {
            var m = new Member { FullName = $"VS{i}", Role = "Member" };
            db.Members.Add(m);
            await db.SaveChangesAsync();
            db.ClassEnrollments.Add(new ClassEnrollment
            {
                ClassId = todayClass.Id, MemberId = m.Id,
                Status = i < 2 ? "Active" : "Removed", EnrolledAt = now, EnrolledBy = "test"
            });
        }
        var mFull = new Member { FullName = "VSFull", Role = "Member" };
        db.Members.Add(mFull);
        await db.SaveChangesAsync();
        db.ClassEnrollments.Add(new ClassEnrollment
        {
            ClassId = fullClass.Id, MemberId = mFull.Id, Status = "Active",
            EnrolledAt = now, EnrolledBy = "test"
        });
        await db.SaveChangesAsync();
    }

    private async Task<HomeViewModel> GetModelAsync()
    {
        var db = new AppDbContext(_options);
        var controller = new HomeController(db);
        var result = await controller.Index();
        var view = result as ViewResult;
        Assert.That(view, Is.Not.Null, "Home.Index phải trả ViewResult");
        return (HomeViewModel)view!.Model!;
    }

    [Test]
    public async Task Index_ActiveClasses_OnlyActiveVisible_AndTodayFirst()
    {
        var vm = await GetModelAsync();

        Assert.That(vm.ActiveClasses, Has.Count.EqualTo(2),
            "Chỉ 2 lớp Active + IsActive mới được hiển thị (Ended/ẩn bị loại).");
        Assert.That(vm.ActiveClasses.Select(c => c.Name),
            Is.EqualTo(new[] { "Boxing Nâng Cao", "Kickboxing Cơ Bản" }),
            "Lớp học hôm nay phải đứng trước.");

        var today = vm.ActiveClasses[0];
        Assert.That(today.IsToday, Is.True);
        Assert.That(today.EnrolledCount, Is.EqualTo(2), "Chỉ đếm enrollment Active, không tính Removed.");
        Assert.That(today.Capacity, Is.EqualTo(10));
        Assert.That(today.LocationName, Is.EqualTo("Cơ sở 1"));
        Assert.That(today.ClassCode, Is.EqualTo("BX01"));

        var full = vm.ActiveClasses[1];
        Assert.That(full.IsToday, Is.False);
        Assert.That(full.EnrolledCount, Is.EqualTo(1));
        Assert.That(full.EnrolledCount >= full.Capacity, Is.True, "Lớp đầy để view ẩn nút đăng ký.");
    }
}
