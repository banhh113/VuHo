using CLBVo.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin")]
[Route("admin/users")]
public class AdminUsersController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AdminUsersController(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var users = await _userManager.Users.ToListAsync();
        ViewBag.Roles = await _roleManager.Roles.Select(r => r.Name).ToListAsync();

        var userRoles = new Dictionary<string, IList<string>>();
        foreach (var user in users)
        {
            userRoles[user.Id] = await _userManager.GetRolesAsync(user);
        }
        ViewBag.UserRoles = userRoles;

        return View(users);
    }

    [HttpGet("create")]
    public IActionResult Create()
    {
        // Chỉ cho phép tạo tài khoản Quản lý hoặc HLV
        ViewBag.Roles = new List<string> { "Staff", "HLV" };
        return View();
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string email, string password, string role)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(role))
        {
            ModelState.AddModelError("", "Vui lòng nhập đầy đủ thông tin.");
            ViewBag.Roles = new List<string> { "Staff", "HLV" };
            return View();
        }

        if (role != "Staff" && role != "HLV")
        {
            ModelState.AddModelError("", "Chỉ được tạo tài khoản Quản lý hoặc Huấn luyện viên.");
            ViewBag.Roles = new List<string> { "Staff", "HLV" };
            return View();
        }

        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await _userManager.CreateAsync(user, password);

        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, role);
            TempData["Success"] = $"Đã tạo tài khoản {email} với quyền {RoleLabels.Get(role)}.";
            return RedirectToAction(nameof(Index));
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError("", error.Description);
        }
        ViewBag.Roles = new List<string> { "Staff", "HLV" };
        return View();
    }

    [HttpPost("change-role")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(string userId, string newRole)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        // 1. Không cho tự đổi quyền của chính mình
        var currentUserId = _userManager.GetUserId(User);
        if (userId == currentUserId)
        {
            TempData["Error"] = "Bạn không thể tự thay đổi quyền của chính mình.";
            return RedirectToAction(nameof(Index));
        }

        // 2. Chỉ nhận role tồn tại
        if (!await _roleManager.RoleExistsAsync(newRole))
        {
            TempData["Error"] = "Quyền không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var currentRoles = await _userManager.GetRolesAsync(user);

        // 3. Không cho gỡ Admin cuối cùng
        if (currentRoles.Contains("Admin") && newRole != "Admin")
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            if (admins.Count <= 1)
            {
                TempData["Error"] = "Không thể gỡ quyền của Admin cuối cùng.";
                return RedirectToAction(nameof(Index));
            }
        }

        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, newRole);
        await _userManager.UpdateSecurityStampAsync(user); // Force logout

        TempData["Success"] = $"Đã đổi quyền của {user.Email} thành {RoleLabels.Get(newRole)}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("toggle-lock/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLock(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        // Không cho tự khóa chính mình
        var currentUserId = _userManager.GetUserId(User);
        if (id == currentUserId)
        {
            TempData["Error"] = "Bạn không thể tự khóa tài khoản của chính mình.";
            return RedirectToAction(nameof(Index));
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            // Mở khóa
            await _userManager.SetLockoutEndDateAsync(user, null);
            TempData["Success"] = $"Đã mở khóa tài khoản {user.Email}.";
        }
        else
        {
            // Khóa 100 năm
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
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
            await _userManager.UpdateSecurityStampAsync(user); // Force logout
            Console.WriteLine($"[INFO] ResetPassword: {user.Email} | Pass mới: {defaultPassword}");
            TempData["Success"] = $"Đã reset mật khẩu cho {user.Email}. Mật khẩu mới đã ghi vào log server (xem console).";
        }
        else
        {
            TempData["Error"] = "Lỗi reset mật khẩu: " + string.Join(", ", result.Errors.Select(e => e.Description));
        }

        return RedirectToAction(nameof(Index));
    }
}