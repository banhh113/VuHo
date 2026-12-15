using CLBVo.Helpers;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin")]
[Route("admin/users")]
public class AdminUsersController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;

    public AdminUsersController(
        UserManager<IdentityUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IAuditService auditService,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _auditService = auditService;
        _configuration = configuration;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? group = "management")
    {
        var users = await _userManager.Users.ToListAsync();
        ViewBag.Roles = await _roleManager.Roles
            .Where(role => role.Name == "Admin" || role.Name == "Staff" || role.Name == "Coach" || role.Name == "Member")
            .Select(role => role.Name!)
            .ToListAsync();

        // Lấy role của mọi user trong 1 lần join (tránh N+1 GetRolesAsync từng user).
        // AppDbContext kế thừa IdentityDbContext nên truy cập trực tiếp bảng AspNetUserRoles/AspNetRoles.
        var db = HttpContext.RequestServices.GetRequiredService<CLBVo.Data.AppDbContext>();
        var roleRows = await (
            from userRole in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            select new { userRole.UserId, RoleName = role.Name! })
            .ToListAsync();

        var userRoles = new Dictionary<string, IList<string>>();
        foreach (var user in users)
        {
            userRoles[user.Id] = roleRows
                .Where(row => row.UserId == user.Id)
                .Select(row => row.RoleName)
                .ToList();
        }

        ViewBag.TwoFactorEnabled = SecuritySettings.IsTwoFactorEnabled(_configuration);

        var activeGroup = group == "members" ? "members" : "management";
        users = users.Where(user =>
        {
            var roles = userRoles[user.Id];
            return activeGroup == "members"
                ? roles.Contains("Member") && !roles.Contains("Admin") && !roles.Contains("Staff") && !roles.Contains("Coach")
                : roles.Contains("Admin") || roles.Contains("Staff") || roles.Contains("Coach");
        }).ToList();

        ViewBag.UserRoles = userRoles;
        ViewBag.ActiveGroup = activeGroup;

        return View(users);
    }

    [HttpGet("create")]
    public IActionResult Create()
    {
        ViewBag.Roles = new List<string> { "Admin", "Staff", "Coach", "Member" };
        return View();
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string email, string password, string role)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(role))
        {
            ModelState.AddModelError("", "Vui lòng nhập đầy đủ thông tin.");
            ViewBag.Roles = new List<string> { "Admin", "Staff", "Coach", "Member" };
            return View();
        }

        if (role is not ("Admin" or "Staff" or "Coach" or "Member") || !await _roleManager.RoleExistsAsync(role))
        {
            ModelState.AddModelError("", "Quyền không hợp lệ.");
            ViewBag.Roles = new List<string> { "Admin", "Staff", "Coach", "Member" };
            return View();
        }

        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await _userManager.CreateAsync(user, password);

        if (result.Succeeded)
        {
            var claimResult = await _userManager.AddClaimAsync(
                user,
                new Claim(SecurityClaimTypes.MustChangePassword, "true"));
            if (!claimResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                ModelState.AddModelError("", "Không thể áp dụng yêu cầu đổi mật khẩu lần đầu. Tài khoản chưa được tạo.");
                ViewBag.Roles = new List<string> { "Admin", "Staff", "Coach", "Member" };
                return View();
            }

            await _userManager.AddToRoleAsync(user, role);
            TempData["Success"] = $"Đã tạo tài khoản {email} với quyền {RoleLabels.Get(role)}.";
            return RedirectToAction(nameof(Index));
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError("", error.Description);
        }
        ViewBag.Roles = new List<string> { "Admin", "Staff", "Coach", "Member" };
        return View();
    }

    [HttpPost("change-role")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(string userId, string newRole)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        var currentUserId = _userManager.GetUserId(User);
        if (userId == currentUserId)
        {
            TempData["Error"] = "Bạn không thể tự thay đổi quyền của chính mình.";
            return RedirectToAction(nameof(Index));
        }

        if (newRole is not ("Admin" or "Staff" or "Coach" or "Member") || !await _roleManager.RoleExistsAsync(newRole))
        {
            TempData["Error"] = "Quyền không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        if (currentRoles.Contains("Admin") && newRole != "Admin")
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            if (admins.Count <= 1)
            {
                TempData["Error"] = "Không thể gỡ quyền của Admin cuối cùng.";
                return RedirectToAction(nameof(Index));
            }
        }

        var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
        if (!removeResult.Succeeded)
        {
            TempData["Error"] = "Không thể cập nhật quyền tài khoản.";
            return RedirectToAction(nameof(Index));
        }

        var addResult = await _userManager.AddToRoleAsync(user, newRole);
        if (!addResult.Succeeded)
        {
            if (currentRoles.Count > 0)
                await _userManager.AddToRolesAsync(user, currentRoles);
            TempData["Error"] = "Không thể cập nhật quyền tài khoản.";
            return RedirectToAction(nameof(Index));
        }

        await _userManager.UpdateSecurityStampAsync(user);
        await _auditService.LogAsync("ChangeRole", "User", user.Id, $"Đổi role thành {newRole}.");

        TempData["Success"] = $"Đã đổi quyền của {user.Email} thành {RoleLabels.Get(newRole)}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("toggle-lock/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        var currentUserId = _userManager.GetUserId(User);
        if (id == currentUserId)
        {
            TempData["Error"] = "Bạn không thể tự khóa tài khoản của chính mình.";
            return RedirectToAction(nameof(Index));
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            var result = await _userManager.SetLockoutEndDateAsync(user, null);
            if (!result.Succeeded)
            {
                TempData["Error"] = "Không thể mở khóa tài khoản.";
                return RedirectToAction(nameof(Index));
            }
            await _auditService.LogAsync("Unlock", "User", user.Id, "Mở khóa tài khoản.");
            TempData["Success"] = $"Đã mở khóa tài khoản {user.Email}.";
        }
        else
        {
            var result = await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
            if (!result.Succeeded)
            {
                TempData["Error"] = "Không thể khóa tài khoản.";
                return RedirectToAction(nameof(Index));
            }
            await _auditService.LogAsync("Lock", "User", user.Id, "Khóa tài khoản.");
            TempData["Success"] = $"Đã khóa tài khoản {user.Email}.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("reset-password/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        var defaultPassword = PasswordHelper.GenerateRandomPassword();
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, defaultPassword);

        if (result.Succeeded)
        {
            var claims = await _userManager.GetClaimsAsync(user);
            if (!claims.Any(claim => claim.Type == SecurityClaimTypes.MustChangePassword))
            {
                var claimResult = await _userManager.AddClaimAsync(
                    user,
                    new Claim(SecurityClaimTypes.MustChangePassword, "true"));
                if (!claimResult.Succeeded)
                {
                    TempData["Error"] = "Mật khẩu đã được đặt lại nhưng không thể bật yêu cầu đổi mật khẩu lần đầu.";
                    return RedirectToAction(nameof(Index));
                }
            }

            await _userManager.UpdateSecurityStampAsync(user);
            await _auditService.LogAsync("ResetPassword", "User", user.Id, "Đặt lại mật khẩu.");
            TempData["Success"] = $"Đã reset mật khẩu cho {user.Email}. Mật khẩu mới là: {defaultPassword}";
        }
        else
        {
            TempData["Error"] = "Lỗi reset mật khẩu: " + string.Join(", ", result.Errors.Select(e => e.Description));
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("disable-two-factor/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DisableTwoFactor(string id)
    {
        if (!SecuritySettings.IsTwoFactorEnabled(_configuration))
        {
            TempData["Error"] = "Tính năng xác thực hai bước đang tắt trong cấu hình hệ thống.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        var currentUserId = _userManager.GetUserId(User);
        if (id == currentUserId)
        {
            TempData["Error"] = "Bạn không thể tắt xác thực hai bước của chính mình tại đây.";
            return RedirectToAction(nameof(Index));
        }

        if (!user.TwoFactorEnabled)
        {
            TempData["Error"] = "Xác thực hai bước chưa được bật cho tài khoản này.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _userManager.SetTwoFactorEnabledAsync(user, false);
        if (!result.Succeeded)
        {
            TempData["Error"] = "Không thể tắt xác thực hai bước cho tài khoản.";
            return RedirectToAction(nameof(Index));
        }

        await _userManager.ResetAuthenticatorKeyAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);
        await _auditService.LogAsync("DisableTwoFactor", "User", user.Id, "Quản trị viên đã tắt xác thực hai bước.");
        TempData["Success"] = $"Đã tắt xác thực hai bước cho {user.Email}.";
        return RedirectToAction(nameof(Index));
    }

    // ==================== HÀM XÓA NHÂN VIÊN (DELETE) ====================
    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        // Không cho phép Admin tự xóa chính mình
        var currentUserId = _userManager.GetUserId(User);
        if (id == currentUserId)
        {
            TempData["Error"] = "Bạn không thể tự xóa tài khoản của chính mình.";
            return RedirectToAction(nameof(Index));
        }

        // Kiểm tra xem có phải Admin cuối cùng không
        var roles = await _userManager.GetRolesAsync(user);
        if (roles.Contains("Admin"))
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            if (admins.Count <= 1)
            {
                TempData["Error"] = "Không thể xóa Admin cuối cùng của hệ thống.";
                return RedirectToAction(nameof(Index));
            }
        }

        var result = await _userManager.DeleteAsync(user);
        if (result.Succeeded)
        {
            TempData["Success"] = $"Đã xóa vĩnh viễn tài khoản {user.Email}.";
        }
        else
        {
            TempData["Error"] = "Lỗi khi xóa tài khoản: " + string.Join(", ", result.Errors.Select(e => e.Description));
        }

        return RedirectToAction(nameof(Index));
    }
}
