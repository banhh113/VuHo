using CLBVo.ViewModels;
using CLBVo.Services;
using CLBVo.Helpers;
using CLBVo.Data;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using QRCoder;
using System.Globalization;
using System.Security.Claims;

namespace CLBVo.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly UserManager<IdentityUser> _users;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly AppDbContext _db;
    private bool TwoFactorGateEnabled => SecuritySettings.IsTwoFactorEnabled(_configuration);

    public AccountController(
        SignInManager<IdentityUser> signIn,
        UserManager<IdentityUser> users,
        IEmailService emailService,
        IConfiguration configuration,
        AppDbContext db)
    {
        _signIn = signIn;
        _users = users;
        _emailService = emailService;
        _configuration = configuration;
        _db = db;
    }

    [HttpGet("/account/login")]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpGet("/account/forgot-password")]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost("/account/forgot-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _users.FindByEmailAsync(model.Email);
        if (user?.Email != null)
        {
            var token = await _users.GeneratePasswordResetTokenAsync(user);
            var resetUrl = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { email = user.Email, token },
                Request.Scheme);

            if (!string.IsNullOrWhiteSpace(resetUrl))
            {
                await _emailService.SendEmailAsync(
                    user.Email,
                    "Đặt lại mật khẩu - CLB Vũ Hổ",
                    $"Bạn vừa yêu cầu đặt lại mật khẩu tài khoản CLB Vũ Hổ.\n\n"
                    + $"Mở liên kết sau để tạo mật khẩu mới (liên kết có thời hạn):\n{resetUrl}\n\n"
                    + "Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email.");
            }
        }

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet("/account/forgot-password-confirmation")]
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }

    [HttpGet("/account/reset-password")]
    public IActionResult ResetPassword(string? email, string? token)
    {
        return View(new ResetPasswordViewModel
        {
            Email = email ?? "",
            Token = token ?? ""
        });
    }

    [HttpPost("/account/reset-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _users.FindByEmailAsync(model.Email);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.");
            return View(model);
        }

        var result = await _users.ResetPasswordAsync(user, model.Token, model.Password);
        if (result.Succeeded)
        {
            var claimResult = await EnsureMustChangePasswordClaimAsync(user);
            if (!claimResult.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Mật khẩu đã được đặt lại nhưng không thể áp dụng yêu cầu đổi mật khẩu khi đăng nhập. Vui lòng liên hệ quản trị viên.");
                return View(model);
            }
            return RedirectToAction(nameof(ResetPasswordConfirmation));
        }

        ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.");
        return View(model);
    }

    [HttpGet("/account/reset-password-confirmation")]
    public IActionResult ResetPasswordConfirmation()
    {
        return View();
    }

    [HttpPost("/account/login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(model);

        var result = await _signIn.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        
        if (result.Succeeded)
        {
            var user = await _users.FindByEmailAsync(model.Email);
            return user == null
                ? RedirectToAction("Index", "Home")
                : await CompleteSuccessfulSignInAsync(user, returnUrl);
        }

        if (result.RequiresTwoFactor)
        {
            if (TwoFactorGateEnabled)
            {
                return View("TwoFactorLogin", new TwoFactorLoginViewModel
                {
                    RememberMe = model.RememberMe,
                    ReturnUrl = returnUrl
                });
            }

            // Gate đang TẮT nhưng tài khoản vẫn bật 2FA trong DB:
            // PasswordSignInAsync trả RequiresTwoFactor (Succeeded=false),
            // nên phải hoàn tất đăng nhập tại đây thay vì báo sai mật khẩu.
            var user = await _users.FindByEmailAsync(model.Email);
            if (user != null)
            {
                // SignInAsync phát hành cookie đầy đủ mà không kiểm tra lại 2FA.
                await _signIn.SignInAsync(user, model.RememberMe);
                return await CompleteSuccessfulSignInAsync(user, returnUrl);
            }
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError("", "Tài khoản đã bị khóa do đăng nhập sai quá 5 lần. Vui lòng thử lại sau 10 phút.");
            return View(model);
        }

        ModelState.AddModelError("", "Email hoặc mật khẩu không đúng.");
        return View(model);
    }

    [HttpPost("/account/login-2fa")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginWithAuthenticator(TwoFactorLoginViewModel model)
    {
        if (!TwoFactorGateEnabled)
            return RedirectToAction("Login");
        if (!ModelState.IsValid)
            return View("TwoFactorLogin", model);

        var user = await _signIn.GetTwoFactorAuthenticationUserAsync();
        if (user == null)
            return RedirectToAction(nameof(Login));

        var code = NormalizeAuthenticatorCode(model.Code);
        var result = await _signIn.TwoFactorAuthenticatorSignInAsync(
            code,
            model.RememberMe,
            rememberClient: false);

        if (result.Succeeded)
            return await CompleteSuccessfulSignInAsync(user, model.ReturnUrl);

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản đã bị khóa do đăng nhập sai quá 5 lần. Vui lòng thử lại sau 10 phút.");
            return View("TwoFactorLogin", model);
        }

        ModelState.AddModelError(string.Empty, "Mã xác thực không hợp lệ hoặc đã hết hạn.");
        return View("TwoFactorLogin", model);
    }

    [HttpPost("/account/login-recovery-code")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LoginWithRecoveryCode(TwoFactorLoginViewModel model)
    {
        if (!TwoFactorGateEnabled)
            return RedirectToAction("Login");
        if (!ModelState.IsValid)
            return View("TwoFactorLogin", model);

        var user = await _signIn.GetTwoFactorAuthenticationUserAsync();
        if (user == null)
            return RedirectToAction(nameof(Login));

        var result = await _signIn.TwoFactorRecoveryCodeSignInAsync(model.Code.Trim());
        if (result.Succeeded)
            return await CompleteSuccessfulSignInAsync(user, model.ReturnUrl);

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản đã bị khóa do đăng nhập sai quá 5 lần. Vui lòng thử lại sau 10 phút.");
            return View("TwoFactorLogin", model);
        }

        ModelState.AddModelError(string.Empty, "Mã khôi phục không hợp lệ hoặc đã được sử dụng.");
        return View("TwoFactorLogin", model);
    }

    [HttpPost("/account/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    // TRANG BÁO LỖI 403
    [HttpGet("/account/access-denied")]
    public IActionResult AccessDenied()
    {
        return View();
    }

    [HttpGet("/account/change-password")]
    [Authorize]
    public IActionResult ChangePassword()
    {
        return View();
    }

    [HttpPost("/account/change-password")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _users.GetUserAsync(User);
        if (user == null) return RedirectToAction("Login");

        var result = await _users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);

        if (result.Succeeded)
        {
            var passwordClaim = (await _users.GetClaimsAsync(user))
                .Where(claim => claim.Type == SecurityClaimTypes.MustChangePassword)
                .ToList();
            if (passwordClaim.Count > 0)
            {
                var removeResult = await _users.RemoveClaimsAsync(user, passwordClaim);
                if (!removeResult.Succeeded)
                {
                    ModelState.AddModelError(string.Empty, "Đã đổi mật khẩu nhưng không thể hoàn tất cập nhật bảo mật. Vui lòng liên hệ quản trị viên.");
                    return View(model);
                }
            }

            var promptStaff = TwoFactorGateEnabled
                && await _users.IsInRoleAsync(user, "Staff")
                && !user.TwoFactorEnabled
                && !(await _users.GetClaimsAsync(user))
                    .Any(claim => claim.Type == SecurityClaimTypes.StaffTwoFactorPrompted);
            if (promptStaff)
            {
                var promptResult = await _users.AddClaimAsync(
                    user,
                    new Claim(SecurityClaimTypes.StaffTwoFactorPrompted, "true"));
                promptStaff = promptResult.Succeeded;
            }

            await _users.UpdateSecurityStampAsync(user);
            await _signIn.RefreshSignInAsync(user);
            TempData["Success"] = "Đổi mật khẩu thành công!";

            if (promptStaff)
                return RedirectToAction(nameof(Security), new { recommended = true });
            
            if (User.IsInRole("Admin") || User.IsInRole("Staff"))
                return RedirectToAction("Index", "Admin");
            // HLV vẫn xem được web công khai như khách đã đăng nhập:
            // đăng nhập xong về trang chủ, nút "Trang HLV" ở header đưa vào /coach.
            if (User.IsInRole("Coach"))
                return RedirectToAction("Index", "Home");
            if (User.IsInRole("Member"))
                return RedirectToAction("Index", "MemberPortal");
                
            return RedirectToAction("Index", "Home");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError("", error.Description);
        }
        return View(model);
    }

    [HttpGet("/account/security")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<IActionResult> Security(bool recommended = false, string? required = null)
    {
        var user = await _users.GetUserAsync(User);
        if (user == null || !TwoFactorGateEnabled)
            return RedirectToAction(nameof(Login));

        var model = await CreateSecurityViewModelAsync(user);
        if (required == "admin")
            model.StatusMessage = "Thời hạn bật xác thực hai bước cho tài khoản quản trị đã hết. Hãy hoàn tất thiết lập để tiếp tục.";
        else if (recommended)
            model.StatusMessage = "Hãy bật xác thực hai bước để tăng cường bảo vệ tài khoản nhân viên.";
        return View(model);
    }

    [HttpPost("/account/security/enable")]
    [Authorize(Roles = "Admin,Staff")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnableTwoFactor(AccountSecurityViewModel model)
    {
        var user = await _users.GetUserAsync(User);
        if (user == null || !TwoFactorGateEnabled)
            return RedirectToAction(nameof(Login));

        if (!ModelState.IsValid)
            return View("Security", await CreateSecurityViewModelAsync(user, "Vui lòng nhập mã xác thực hợp lệ."));

        var code = NormalizeAuthenticatorCode(model.Code);
        var valid = await _users.VerifyTwoFactorTokenAsync(
            user,
            _users.Options.Tokens.AuthenticatorTokenProvider,
            code);
        if (!valid)
            return View("Security", await CreateSecurityViewModelAsync(user, "Mã xác thực không hợp lệ. Hãy kiểm tra thời gian trên thiết bị và thử lại."));

        var enableResult = await _users.SetTwoFactorEnabledAsync(user, true);
        if (!enableResult.Succeeded)
            return View("Security", await CreateSecurityViewModelAsync(user, "Không thể bật xác thực hai bước. Vui lòng thử lại."));

        var recoveryCodes = await _users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);

        var enabledModel = await CreateSecurityViewModelAsync(user);
        enabledModel.RecoveryCodes = recoveryCodes?.ToList() ?? new List<string>();
        enabledModel.StatusMessage = "Đã bật xác thực hai bước. Lưu các mã khôi phục bên dưới ngay bây giờ; chúng sẽ chỉ hiển thị lần này.";
        return View("Security", enabledModel);
    }

    private async Task<IActionResult> CompleteSuccessfulSignInAsync(IdentityUser user, string? returnUrl)
    {
        var activity = await _db.UserActivities.FindAsync(user.Id);
        if (activity == null)
        {
            activity = new UserActivity { UserId = user.Id };
            _db.UserActivities.Add(activity);
        }
        activity.LastLoginAt = TimeHelper.NowVN();
        activity.InactivityAlertSentAt = null;
        await _db.SaveChangesAsync(HttpContext.RequestAborted);

        var claims = await _users.GetClaimsAsync(user);
        var shouldRefresh = false;
        if (TwoFactorGateEnabled
            && await _users.IsInRoleAsync(user, "Admin")
            && !claims.Any(claim => claim.Type == SecurityClaimTypes.AdminFirstLoginUtc))
        {
            var firstLoginClaim = new Claim(
                SecurityClaimTypes.AdminFirstLoginUtc,
                DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            var claimResult = await _users.AddClaimAsync(user, firstLoginClaim);
            if (!claimResult.Succeeded)
                throw new InvalidOperationException("Unable to record the administrator's first login date.");
            shouldRefresh = true;
        }

        var promptStaff = false;
        var requiresPasswordChange = claims.Any(claim =>
            claim.Type == SecurityClaimTypes.MustChangePassword
            && string.Equals(claim.Value, "true", StringComparison.OrdinalIgnoreCase));
        if (TwoFactorGateEnabled
            && await _users.IsInRoleAsync(user, "Staff")
            && !user.TwoFactorEnabled
            && !requiresPasswordChange
            && !claims.Any(claim => claim.Type == SecurityClaimTypes.StaffTwoFactorPrompted))
        {
            var promptResult = await _users.AddClaimAsync(
                user,
                new Claim(SecurityClaimTypes.StaffTwoFactorPrompted, "true"));
            promptStaff = promptResult.Succeeded;
            shouldRefresh |= promptResult.Succeeded;
        }

        if (shouldRefresh)
            await _signIn.RefreshSignInAsync(user);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        if (promptStaff)
            return RedirectToAction(nameof(Security), new { recommended = true });

        if (await _users.IsInRoleAsync(user, "Admin") || await _users.IsInRoleAsync(user, "Staff"))
            return RedirectToAction("Index", "Admin");

        if (await _users.IsInRoleAsync(user, "Coach"))
            return RedirectToAction("Index", "Home");

        if (await _users.IsInRoleAsync(user, "Member"))
            return RedirectToAction("Index", "MemberPortal");

        return RedirectToAction("Index", "Home");
    }

    private async Task<AccountSecurityViewModel> CreateSecurityViewModelAsync(
        IdentityUser user,
        string? statusMessage = null)
    {
        var isAdmin = await _users.IsInRoleAsync(user, "Admin");
        var model = new AccountSecurityViewModel
        {
            TwoFactorEnabled = user.TwoFactorEnabled,
            IsAdmin = isAdmin,
            IsStaff = await _users.IsInRoleAsync(user, "Staff"),
            StatusMessage = statusMessage
        };

        if (TwoFactorGateEnabled && isAdmin)
        {
            var claims = await _users.GetClaimsAsync(user);
            var firstLogin = claims.FirstOrDefault(c => c.Type == SecurityClaimTypes.AdminFirstLoginUtc)?.Value;
            var deadlineDays = GetAdminTwoFactorDeadlineDays();
            if (DateTimeOffset.TryParse(firstLogin, CultureInfo.InvariantCulture, DateTimeStyles.None, out var firstLoginAt))
            {
                model.AdminDeadline = firstLoginAt.AddDays(deadlineDays);
                model.AdminDeadlineExpired = !user.TwoFactorEnabled && DateTimeOffset.UtcNow >= model.AdminDeadline.Value;
            }
        }

        if (TwoFactorGateEnabled && !user.TwoFactorEnabled)
        {
            var key = await _users.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(key))
            {
                var resetResult = await _users.ResetAuthenticatorKeyAsync(user);
                if (!resetResult.Succeeded)
                {
                    model.StatusMessage = "Không thể khởi tạo mã xác thực. Vui lòng tải lại trang hoặc liên hệ quản trị viên.";
                    return model;
                }
                key = await _users.GetAuthenticatorKeyAsync(user);
            }

            if (!string.IsNullOrEmpty(key))
            {
                model.SharedKey = FormatAuthenticatorKey(key);
                var issuer = "CLB Vu Ho";
                var accountName = user.Email ?? user.UserName ?? user.Id;
                var label = Uri.EscapeDataString($"{issuer}:{accountName}");
                var uri = $"otpauth://totp/{label}?secret={key}&issuer={Uri.EscapeDataString(issuer)}&digits=6";
                using var generator = new QRCodeGenerator();
                using var qrData = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
                var qrCode = new PngByteQRCode(qrData);
                model.QrCodeDataUri = $"data:image/png;base64,{Convert.ToBase64String(qrCode.GetGraphic(8))}";
            }
        }

        return model;
    }

    private int GetAdminTwoFactorDeadlineDays()
    {
        var value = _configuration[SecuritySettings.AdminDeadlineDaysKey];
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) && days >= 0
            ? days
            : 7;
    }

    private async Task<IdentityResult> EnsureMustChangePasswordClaimAsync(IdentityUser user)
    {
        var claims = await _users.GetClaimsAsync(user);
        if (claims.Any(claim => claim.Type == SecurityClaimTypes.MustChangePassword))
            return IdentityResult.Success;

        return await _users.AddClaimAsync(user, new Claim(SecurityClaimTypes.MustChangePassword, "true"));
    }

    private static string NormalizeAuthenticatorCode(string code)
    {
        var normalized = code.Replace(" ", "").Replace("-", "");
        return normalized.All(character => character >= '0' && character <= '9')
            ? normalized
            : "";
    }

    private static string FormatAuthenticatorKey(string key) =>
        string.Join(" ", Enumerable.Range(0, (key.Length + 3) / 4)
            .Select(index => key.Substring(index * 4, Math.Min(4, key.Length - index * 4))));
}
