using System.Security.Claims;
using CLBVo.Controllers;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using CLBVo.ViewModels.AdminClasses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CLBVo.Tests;

/// <summary>
/// Kiểm thử Role HLV (Coach): AI scope, quyền lớp theo phân công thật,
/// điểm danh tay chống trùng và ghi nhận xét tiến độ đúng lớp.
/// Chạy trên SQLite tạm — không phải kiểm thử SQL Server/Gemini thật.
/// </summary>
[TestFixture]
public sealed class CoachRoleTests
{
    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }

    private sealed class FakeNotifications : INotificationService
    {
        public Task NotifyPermissionHoldersAsync(string permissionKey, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyUserAsync(string userId, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MarkUrlAsReadAsync(string userId, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    /// <summary>Đếm thông báo thay vì no-op, để kiểm chứng AdminClasses thật sự gửi.</summary>
    private sealed class CountingNotifications : INotificationService
    {
        public List<(string UserId, string Title, string Url)> Sent { get; } = new();
        public Task NotifyPermissionHoldersAsync(string permissionKey, string title, string body, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyUserAsync(string userId, string title, string body, string url, CancellationToken cancellationToken = default)
        {
            Sent.Add((userId, title, url));
            return Task.CompletedTask;
        }
        public Task MarkUrlAsReadAsync(string userId, string url, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeAudit : IAuditService
    {
        public Task LogAsync(string action, string entityType, string? entityId = null, string? details = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
        public void AddLog(string action, string entityType, string? entityId = null, string? details = null) { }
    }

    private sealed class InMemoryUserStore : IUserStore<IdentityUser>, IUserRoleStore<IdentityUser>, IUserEmailStore<IdentityUser>, IUserPasswordStore<IdentityUser>
    {
        private readonly Dictionary<string, IdentityUser> _users = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HashSet<string>> _roles = new(StringComparer.OrdinalIgnoreCase);
        public void Add(IdentityUser user) => _users[user.Id] = user;
        public IdentityUser? Get(string id) => _users.TryGetValue(id, out var u) ? u : null;
        public void AddRole(string userId, string role)
        {
            if (!_roles.TryGetValue(userId, out var set)) { set = new HashSet<string>(StringComparer.OrdinalIgnoreCase); _roles[userId] = set; }
            set.Add(role);
        }

        public void Dispose() { }
        public Task<IdentityResult> CreateAsync(IdentityUser user, CancellationToken cancellationToken = default) { Add(user); return Task.FromResult(IdentityResult.Success); }
        public Task<IdentityResult> DeleteAsync(IdentityUser user, CancellationToken cancellationToken = default) { _users.Remove(user.Id); return Task.FromResult(IdentityResult.Success); }
        public Task<IdentityUser?> FindByIdAsync(string userId, CancellationToken cancellationToken = default) => Task.FromResult(Get(userId));
        public Task<IdentityUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken = default)
            => Task.FromResult(_users.Values.FirstOrDefault(u => string.Equals(u.NormalizedUserName, normalizedUserName, StringComparison.OrdinalIgnoreCase)));
        public Task<string?> GetNormalizedUserNameAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(user.NormalizedUserName);
        public Task<string> GetUserIdAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(user.Id);
        public Task<string?> GetUserNameAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(user.UserName);
        public Task SetNormalizedUserNameAsync(IdentityUser user, string? normalizedName, CancellationToken cancellationToken = default) { user.NormalizedUserName = normalizedName; return Task.CompletedTask; }
        public Task SetUserNameAsync(IdentityUser user, string? userName, CancellationToken cancellationToken = default) { user.UserName = userName; return Task.CompletedTask; }
        public Task<IdentityResult> UpdateAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(IdentityResult.Success);
        public Task AddToRoleAsync(IdentityUser user, string normalizedRoleName, CancellationToken cancellationToken = default) { AddRole(user.Id, normalizedRoleName); return Task.CompletedTask; }
        public Task<IList<string>> GetRolesAsync(IdentityUser user, CancellationToken cancellationToken = default)
            => Task.FromResult<IList<string>>(_roles.TryGetValue(user.Id, out var s) ? s.ToList() : new List<string>());
        public Task<bool> IsInRoleAsync(IdentityUser user, string normalizedRoleName, CancellationToken cancellationToken = default)
            => Task.FromResult(_roles.TryGetValue(user.Id, out var s) && s.Contains(normalizedRoleName));
        public Task RemoveFromRoleAsync(IdentityUser user, string normalizedRoleName, CancellationToken cancellationToken = default)
        {
            if (_roles.TryGetValue(user.Id, out var s)) s.Remove(normalizedRoleName);
            return Task.CompletedTask;
        }
        public Task<IList<IdentityUser>> GetUsersInRoleAsync(string normalizedRoleName, CancellationToken cancellationToken = default)
            => Task.FromResult<IList<IdentityUser>>(_roles
                .Where(kv => kv.Value.Contains(normalizedRoleName))
                .Select(kv => _users[kv.Key])
                .ToList());
        public Task SetEmailAsync(IdentityUser user, string? email, CancellationToken cancellationToken = default) { user.Email = email; return Task.CompletedTask; }
        public Task<string?> GetEmailAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(user.Email);
        public Task<bool> GetEmailConfirmedAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(user.EmailConfirmed);
        public Task SetEmailConfirmedAsync(IdentityUser user, bool confirmed, CancellationToken cancellationToken = default) { user.EmailConfirmed = confirmed; return Task.CompletedTask; }
        public Task<IdentityUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
            => Task.FromResult(_users.Values.FirstOrDefault(u => string.Equals(u.NormalizedEmail, normalizedEmail, StringComparison.OrdinalIgnoreCase)));
        public Task<string?> GetNormalizedEmailAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(user.NormalizedEmail);
        public Task SetNormalizedEmailAsync(IdentityUser user, string? normalizedEmail, CancellationToken cancellationToken = default) { user.NormalizedEmail = normalizedEmail; return Task.CompletedTask; }
        public Task SetPasswordHashAsync(IdentityUser user, string? passwordHash, CancellationToken cancellationToken = default) { user.PasswordHash = passwordHash; return Task.CompletedTask; }
        public Task<string?> GetPasswordHashAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(user.PasswordHash);
        public Task<bool> HasPasswordAsync(IdentityUser user, CancellationToken cancellationToken = default) => Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));
    }

    private sealed class FakeRolePermissions : IRolePermissionService
    {
        public Task<HashSet<string>> GetPermissionsAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
            => Task.FromResult(new HashSet<string>());
        public Task<bool> HasPermissionAsync(ClaimsPrincipal user, string permissionKey, CancellationToken cancellationToken = default)
            => Task.FromResult(permissionKey == "inventory-management" ? false : false);
        public Task InvalidateAsync(string roleName) => Task.CompletedTask;
    }

    private string _dbPath = null!;
    private DbContextOptions<AppDbContext> _options = null!;

    private const string CoachAId = "coach-a";
    private const string CoachBId = "coach-b";
    private const string MemberUserId = "member-user";

    [SetUp]
    public async Task SetUp()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"clbvo-coach-{Guid.NewGuid():N}.db");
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

    private async Task<(int classA, int classB, int memberA, int memberB)> SeedAsync()
    {
        await using var db = new AppDbContext(_options);
        var coachA = new Member { FullName = "HLV A", Role = "Coach", Category = "HLV", UserId = CoachAId };
        var coachB = new Member { FullName = "HLV B", Role = "Coach", Category = "HLV", UserId = CoachBId };
        var studentA = new Member { FullName = "Võ Sinh A", Role = "Member", Category = "Võ sinh", Level = "Đai xanh" };
        var studentB = new Member { FullName = "Võ Sinh B", Role = "Member", Category = "Võ sinh" };
        db.Members.AddRange(coachA, coachB, studentA, studentB);

        var classA = new ClassSchedule
        {
            Name = "VH01 Boxing", ClassCode = "VH01", DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(19, 30, 0),
            CoachUserId = CoachAId, CoachName = "HLV A", Capacity = 20,
            IsActive = true, Status = ClassStatus.Active
        };
        var classB = new ClassSchedule
        {
            Name = "VH02 Kickboxing", ClassCode = "VH02", DayOfWeek = DayOfWeek.Tuesday,
            StartTime = new TimeSpan(19, 0, 0), EndTime = new TimeSpan(20, 30, 0),
            CoachUserId = CoachBId, CoachName = "HLV B", Capacity = 20,
            IsActive = true, Status = ClassStatus.Active
        };
        db.ClassSchedules.AddRange(classA, classB);
        await db.SaveChangesAsync();

        // Đợt 11: HLV chỉ điểm danh tay được khi võ sinh có gói dùng được trong ngày.
        var coachPkg = new TrainingPackage { Name = "Gói CoachTest", PricePerMonth = 300000m, SessionsPerWeekCount = 3, IsActive = true };
        db.TrainingPackages.Add(coachPkg);
        await db.SaveChangesAsync();
        var today = TimeHelper.NowVN().Date;
        db.MemberSubscriptions.Add(new MemberSubscription
        {
            MemberId = studentA.Id, PackageId = coachPkg.Id,
            StartDate = today.AddDays(-10), EndDate = today.AddDays(20),
            TotalSessions = 12, RemainingSessions = 12, Status = SubscriptionStatus.Active
        });

        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = classA.Id, MemberId = studentA.Id, Status = "Active", EnrolledAt = TimeHelper.NowVN().AddDays(-1) });
        db.ClassEnrollments.Add(new ClassEnrollment { ClassId = classB.Id, MemberId = studentB.Id, Status = "Active", EnrolledAt = TimeHelper.NowVN().AddDays(-1) });
        await db.SaveChangesAsync();
        return (classA.Id, classB.Id, studentA.Id, studentB.Id);
    }

    private static ClaimsPrincipal Principal(string userId, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId), new(ClaimTypes.Name, userId) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private UserManager<IdentityUser> MakeUserManager(params (string Id, string Email)[] users)
    {
        var store = new InMemoryUserStore();
        foreach (var (id, email) in users)
        {
            store.Add(new IdentityUser
            {
                Id = id,
                UserName = email,
                Email = email,
                NormalizedUserName = email.ToUpperInvariant(),
            });
        }
        return new UserManager<IdentityUser>(
            store,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<IdentityUser>(),
            new IUserValidator<IdentityUser>[0],
            new IPasswordValidator<IdentityUser>[0],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<IdentityUser>>.Instance);
    }

    private CoachController MakeCoachController(string userId, params string[] roles)
    {
        var db = new AppDbContext(_options);
        var userManager = MakeUserManager((userId, $"{userId}@test.local"), (CoachAId, "coach-a@test.local"));
        var controller = new CoachController(db, userManager, new FakeAudit());
        var http = new DefaultHttpContext { User = Principal(userId, roles) };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new NullTempDataProvider());
        return controller;
    }

    private AiToolService MakeTools()
    {
        var db = new AppDbContext(_options);
        return new AiToolService(db, new FakeRolePermissions());
    }

    private (AdminClassesController Ctrl, CountingNotifications Notif) MakeAdminClasses(
        UserManager<IdentityUser> userManager)
    {
        var db = new AppDbContext(_options);
        var notif = new CountingNotifications();
        var controller = new AdminClassesController(db, userManager, new FakeAudit(), notif);
        var http = new DefaultHttpContext { User = Principal("admin@test", "Admin") };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new NullTempDataProvider());
        return (controller, notif);
    }

    /// <summary>Ngày trong tháng hiện tại rơi đúng thứ cho trước (mẫu ngày thay cho chọn thứ trong test).</summary>
    private static List<int> ModelDaysFor(DayOfWeek day)
    {
        var today = DateTime.Today;
        return Enumerable.Range(1, DateTime.DaysInMonth(today.Year, today.Month))
            .Where(d => new DateTime(today.Year, today.Month, d).DayOfWeek == day)
            .ToList();
    }

    private static UserManager<IdentityUser> MakeCoachAwareUserManager(params IdentityUser[] users)
    {
        var store = new InMemoryUserStore();
        foreach (var u in users)
        {
            store.Add(u);
        }
        foreach (var u in users)
        {
            store.AddRole(u.Id, "Coach");
        }
        return new UserManager<IdentityUser>(
            store,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<IdentityUser>(),
            new IUserValidator<IdentityUser>[0],
            new IPasswordValidator<IdentityUser>[0],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<IdentityUser>>.Instance);
    }

    [Test]
    public void Catalog_CoachHasNoDashboardOrClassManagement()
    {
        var coachPerms = RolePermissionCatalog.DefaultPermissionsFor("Coach");
        Assert.That(coachPerms, Does.Not.Contain("dashboard"), "HLV không được vào Dashboard quản trị.");
        Assert.That(coachPerms, Does.Not.Contain("class-management"), "HLV không tự phân công/sửa lớp.");
        Assert.That(coachPerms, Does.Contain("coach-schedule"));
        Assert.That(coachPerms, Does.Contain("check-in"));
    }

    [Test]
    public async Task AiTools_CoachSeesOnlyOwnClasses()
    {
        var (classA, classB, memberA, memberB) = await SeedAsync();
        var tools = MakeTools();

        var classesA = await tools.GetMyClassesAsync(CoachAId);
        Assert.That(classesA, Does.Contain("VH01"));
        Assert.That(classesA, Does.Not.Contain("VH02"));

        var rosterA = await tools.GetClassMembersAsync(CoachAId, classA);
        Assert.That(rosterA, Does.Contain("Võ Sinh A"));

        // HLV A hỏi lớp B (không phụ trách) -> từ chối, không lộ danh sách.
        var rosterWrong = await tools.GetClassMembersAsync(CoachAId, classB);
        Assert.That(rosterWrong, Does.Contain("không được phân công"));
        Assert.That(rosterWrong, Does.Not.Contain("Võ Sinh B"));

        // HLV A không đọc được tiến độ/điểm danh võ sinh lớp B.
        var progWrong = await tools.GetMemberProgressAsync(CoachAId, memberB);
        Assert.That(progWrong, Does.Contain("không thuộc lớp"));

        var progOk = await tools.GetMemberProgressAsync(CoachAId, memberA);
        Assert.That(progOk, Does.Contain("TIẾN ĐỘ"));
    }

    [Test]
    public async Task CoachController_IndexForbidsMemberRole()
    {
        await SeedAsync();
        var controller = MakeCoachController(MemberUserId, "Member");
        // Gate kiểm tra Role trước khi đụng UserManager.
        var result = await controller.Index();
        Assert.That(result, Is.InstanceOf<ForbidResult>());
    }

    [Test]
    public async Task CoachController_MarkAttendance_DuplicateSameDayBlocked()
    {
        var (classA, _, memberA, _) = await SeedAsync();
        var controller = MakeCoachController(CoachAId, "Coach");
        var day = TimeHelper.NowVN().Date;

        var first = await controller.MarkAttendance(classA, memberA, day, null);
        Assert.That(first, Is.InstanceOf<RedirectToActionResult>());

        var second = await controller.MarkAttendance(classA, memberA, day, null);
        Assert.That(second, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["Error"]?.ToString(), Does.Contain("điểm danh trùng"));

        await using var db = new AppDbContext(_options);
        var count = await db.AttendanceRecords.CountAsync(a => a.ClassId == classA && a.MemberId == memberA);
        Assert.That(count, Is.EqualTo(1), "Gọi MarkAttendance lần hai cùng ngày qua controller thật phải bị chặn, không tạo bản ghi trùng.");
        var stored = await db.AttendanceRecords.AsNoTracking().SingleAsync(a => a.ClassId == classA && a.MemberId == memberA);
        Assert.That(stored.CheckInTime.Date, Is.EqualTo(day), "CheckInTime phải neo đúng ngày được chọn.");
        Assert.That(stored.MemberSubscriptionId, Is.Not.Null, "Bản ghi tay phải gắn đúng gói của võ sinh (đợt 11).");
        var sub = await db.MemberSubscriptions.AsNoTracking().SingleAsync();
        Assert.That(sub.RemainingSessions, Is.EqualTo(12), "HLV điểm danh tay không trừ buổi (quyết định đã chốt).");
    }

    [Test]
    public async Task AiTools_CoachScheduleAndStatistics_UseAssignedClassesOnly()
    {
        var (classA, classB, memberA, _) = await SeedAsync();
        var tools = MakeTools();

        var schedule = await tools.GetMyScheduleAsync(CoachAId);
        Assert.That(schedule, Does.Contain("VH01"));
        Assert.That(schedule, Does.Not.Contain("VH02"));

        var stats = await tools.GetMyClassStatisticsAsync(CoachAId);
        Assert.That(stats, Does.Contain("VH01"));
        Assert.That(stats, Does.Not.Contain("VH02"));

        var ownAttendance = await tools.GetMemberAttendanceAsync(CoachAId, memberA);
        Assert.That(ownAttendance, Does.Contain("ĐIỂM DANH CỦA Võ Sinh A"));
    }

    [Test]
    public async Task DbSeeder_OldDb_CoachLegacyPermissionsRevoked()
    {
        // Mô phỏng DB cũ trước thay đổi Coach: (Coach, dashboard, true) và
        // (Coach, class-management, true) còn tồn tại trong RolePermissions.
        await using (var setup = new AppDbContext(_options))
        {
            setup.RolePermissions.AddRange(
                new RolePermission { RoleName = "Coach", PermissionKey = "dashboard", IsEnabled = true },
                new RolePermission { RoleName = "Coach", PermissionKey = "class-management", IsEnabled = true },
                new RolePermission { RoleName = "Coach", PermissionKey = "coach-schedule", IsEnabled = true });
            await setup.SaveChangesAsync();
        }

        // Chạy seeder thật qua DI tạm (chỉ cần phần RolePermissions đồng bộ).
        var services = new ServiceCollection();
        services.AddScoped(_ => new AppDbContext(_options));
        services.AddScoped<IUserStore<IdentityUser>>(_ => new InMemoryUserStore());
        services.AddScoped<IUserRoleStore<IdentityUser>>(sp => (IUserRoleStore<IdentityUser>)sp.GetRequiredService<IUserStore<IdentityUser>>());
        services.AddIdentity<IdentityUser, IdentityRole>(o =>
        {
            o.Password.RequireDigit = false;
            o.Password.RequireLowercase = false;
            o.Password.RequireUppercase = false;
            o.Password.RequireNonAlphanumeric = false;
            o.Password.RequiredLength = 4;
        }).AddEntityFrameworkStores<AppDbContext>();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
        await using var provider = services.BuildServiceProvider();
        await DbSeeder.SeedAsync(provider);

        await using var db = new AppDbContext(_options);
        var dash = await db.RolePermissions.AsNoTracking()
            .SingleAsync(p => p.RoleName == "Coach" && p.PermissionKey == "dashboard");
        var clsMgmt = await db.RolePermissions.AsNoTracking()
            .SingleAsync(p => p.RoleName == "Coach" && p.PermissionKey == "class-management");
        var sched = await db.RolePermissions.AsNoTracking()
            .SingleAsync(p => p.RoleName == "Coach" && p.PermissionKey == "coach-schedule");
        Assert.That(dash.IsEnabled, Is.False, "Quyền dashboard legacy của Coach phải bị thu hồi trên DB cũ.");
        Assert.That(clsMgmt.IsEnabled, Is.False, "Quyền class-management legacy của Coach phải bị thu hồi trên DB cũ.");
        Assert.That(sched.IsEnabled, Is.True, "Quyền coach-schedule hợp lệ phải giữ nguyên.");
    }

    [Test]
    public async Task AdminClasses_Create_OverlapAndLockedCoachBlocked_ValidSendsNotification()
    {
        var (classA, _, _, _) = await SeedAsync(); // VH01: Monday 18:00-19:30, coach-a

        IdentityUser CoachUser(string id, bool locked) => new()
        {
            Id = id,
            UserName = $"{id}@test.local",
            Email = $"{id}@test.local",
            NormalizedUserName = $"{id}@test.local".ToUpperInvariant(),
            LockoutEnd = locked ? DateTimeOffset.UtcNow.AddDays(1) : null,
        };

        // 1) Trùng lịch cùng HLV/cùng ngày học chồng giờ -> bị chặn, không tạo lớp, không gửi thông báo.
        // Lớp gốc VH01 học thứ 2 (18:00-19:30); ngày Thứ 2 trong tháng này = ngày 3 (vd) trùng buổi.
        {
            var um = MakeCoachAwareUserManager(CoachUser(CoachAId, locked: false));
            var (ctrl, notif) = MakeAdminClasses(um);
            var model = new ClassInputViewModel
            {
                Name = "Lớp trùng lịch", ClassCode = "TRUNG1", DayOfWeek = DayOfWeek.Monday,
                SelectedDays = ModelDaysFor(DayOfWeek.Monday),
                PickerYear = DateTime.Today.Year, PickerMonth = DateTime.Today.Month,
                StartTime = new TimeSpan(18, 30, 0), EndTime = new TimeSpan(19, 0, 0),
                CoachUserId = CoachAId, Status = ClassStatus.Active, IsActive = true,
            };
            var result = await ctrl.Create(model);
            Assert.That(result, Is.InstanceOf<ViewResult>(), "Trùng lịch phải bị chặn và trả lại form.");
            Assert.That(ctrl.ModelState["CoachUserId"]?.Errors.Select(e => e.ErrorMessage).FirstOrDefault(),
                Does.Contain("trùng lịch"));
            Assert.That(notif.Sent, Is.Empty);
            await using var db = new AppDbContext(_options);
            Assert.That(await db.ClassSchedules.AnyAsync(s => s.ClassCode == "TRUNG1"), Is.False);
        }

        // 2) HLV bị khóa tài khoản -> bị chặn dù không trùng lịch.
        {
            var um = MakeCoachAwareUserManager(CoachUser(CoachAId, locked: true));
            var (ctrl, notif) = MakeAdminClasses(um);
            var model = new ClassInputViewModel
            {
                Name = "Lớp HLV khóa", ClassCode = "KHOA1", DayOfWeek = DayOfWeek.Wednesday,
                SelectedDays = ModelDaysFor(DayOfWeek.Wednesday),
                PickerYear = DateTime.Today.Year, PickerMonth = DateTime.Today.Month,
                StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(19, 0, 0),
                CoachUserId = CoachAId, Status = ClassStatus.Active, IsActive = true,
            };
            var result = await ctrl.Create(model);
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(ctrl.ModelState["CoachUserId"]?.Errors.Select(e => e.ErrorMessage).FirstOrDefault(),
                Does.Contain("khóa tài khoản"));
            Assert.That(notif.Sent, Is.Empty);
            await using var db = new AppDbContext(_options);
            Assert.That(await db.ClassSchedules.AnyAsync(s => s.ClassCode == "KHOA1"), Is.False);
        }

        // 3) Hợp lệ, giờ liền kề không tính trùng -> tạo lớp và gửi thông báo cho HLV.
        {
            var um = MakeCoachAwareUserManager(CoachUser(CoachAId, locked: false));
            var (ctrl, notif) = MakeAdminClasses(um);
            var model = new ClassInputViewModel
            {
                Name = "Lớp liền kề", ClassCode = "LIENKE", DayOfWeek = DayOfWeek.Monday,
                SelectedDays = ModelDaysFor(DayOfWeek.Monday),
                PickerYear = DateTime.Today.Year, PickerMonth = DateTime.Today.Month,
                StartTime = new TimeSpan(19, 30, 0), EndTime = new TimeSpan(20, 30, 0),
                CoachUserId = CoachAId, Status = ClassStatus.Active, IsActive = true,
            };
            var result = await ctrl.Create(model);
            Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
            Assert.That(notif.Sent, Has.Count.EqualTo(1));
            Assert.That(notif.Sent[0].UserId, Is.EqualTo(CoachAId));
            Assert.That(notif.Sent[0].Title, Does.Contain("phân công"));
            await using var db = new AppDbContext(_options);
            Assert.That(await db.ClassSchedules.AnyAsync(s => s.ClassCode == "LIENKE"), Is.True);
        }
        _ = classA;
    }
}
