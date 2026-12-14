using System.Globalization;
using System.Security.Claims;
using CLBVo.Helpers;
using Microsoft.AspNetCore.Identity;

namespace CLBVo.Middleware;

public class AccountSecurityMiddleware
{
    private const string AdminTwoFactorDeadlineSetting = SecuritySettings.AdminDeadlineDaysKey;
    private readonly RequestDelegate _next;
    private readonly IConfiguration _configuration;

    public AccountSecurityMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        _configuration = configuration;
    }

    public async Task InvokeAsync(
        HttpContext context,
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path;
        if (IsStaticAsset(path) || IsPath(path, "/account/logout"))
        {
            await _next(context);
            return;
        }

        var mustChangePassword = string.Equals(
            context.User.FindFirstValue(SecurityClaimTypes.MustChangePassword),
            "true",
            StringComparison.OrdinalIgnoreCase);
        if (mustChangePassword)
        {
            if (!IsPath(path, "/account/change-password") && !IsAccountSecurityPath(path))
                context.Response.Redirect("/account/change-password");
            else
                await _next(context);
            return;
        }

        if (SecuritySettings.IsTwoFactorEnabled(_configuration) && context.User.IsInRole("Admin"))
        {
            var user = await userManager.GetUserAsync(context.User);
            if (user != null && !user.TwoFactorEnabled)
            {
                var firstLogin = await GetOrCreateFirstAdminLoginAsync(context, user, userManager, signInManager);
                var deadlineDays = GetDeadlineDays();
                if (DateTimeOffset.UtcNow >= firstLogin.AddDays(deadlineDays)
                    && !IsAccountSecurityPath(path))
                {
                    context.Response.Redirect("/account/security?required=admin");
                    return;
                }
            }
        }

        await _next(context);
    }

    private async Task<DateTimeOffset> GetOrCreateFirstAdminLoginAsync(
        HttpContext context,
        IdentityUser user,
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager)
    {
        var claim = context.User.FindFirst(SecurityClaimTypes.AdminFirstLoginUtc);
        if (claim == null)
        {
            var claims = await userManager.GetClaimsAsync(user);
            claim = claims.FirstOrDefault(c => c.Type == SecurityClaimTypes.AdminFirstLoginUtc);
            if (claim == null)
            {
                var now = DateTimeOffset.UtcNow;
                claim = new Claim(SecurityClaimTypes.AdminFirstLoginUtc, now.ToString("O", CultureInfo.InvariantCulture));
                var result = await userManager.AddClaimAsync(user, claim);
                if (!result.Succeeded)
                    throw new InvalidOperationException("Unable to record the administrator's first login date.");
            }

            if (context.User.Identity is ClaimsIdentity identity)
                identity.AddClaim(claim);
            await signInManager.RefreshSignInAsync(user);
        }

        if (DateTimeOffset.TryParse(
            claim.Value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var firstLogin))
        {
            return firstLogin.ToUniversalTime();
        }

        var fallback = DateTimeOffset.UtcNow;
        var replacement = new Claim(SecurityClaimTypes.AdminFirstLoginUtc, fallback.ToString("O", CultureInfo.InvariantCulture));
        var oldClaim = (await userManager.GetClaimsAsync(user))
            .FirstOrDefault(c => c.Type == SecurityClaimTypes.AdminFirstLoginUtc);
        if (oldClaim != null)
            await userManager.ReplaceClaimAsync(user, oldClaim, replacement);
        else
            await userManager.AddClaimAsync(user, replacement);

        if (context.User.Identity is ClaimsIdentity currentIdentity)
        {
            currentIdentity.RemoveClaim(claim);
            currentIdentity.AddClaim(replacement);
        }
        await signInManager.RefreshSignInAsync(user);
        return fallback;
    }

    private int GetDeadlineDays()
    {
        var configuredValue = _configuration[AdminTwoFactorDeadlineSetting];
        return int.TryParse(configuredValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days)
            && days >= 0
                ? days
                : 7;
    }

    private static bool IsPath(PathString path, string expected) =>
        string.Equals(path.Value, expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsAccountSecurityPath(PathString path) =>
        string.Equals(path.Value, "/account/security", StringComparison.OrdinalIgnoreCase)
        || (path.Value?.StartsWith("/account/security/", StringComparison.OrdinalIgnoreCase) ?? false);

    private static bool IsStaticAsset(PathString path)
    {
        var value = path.Value ?? "";
        return value.Equals("/favicon.ico", StringComparison.OrdinalIgnoreCase)
            || value.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase)
            || value.Equals("/manifest.json", StringComparison.OrdinalIgnoreCase)
            || value.Equals("/service-worker.js", StringComparison.OrdinalIgnoreCase)
            || value.Equals("/site.webmanifest", StringComparison.OrdinalIgnoreCase)
            || new[] { "/css/", "/js/", "/images/", "/lib/", "/fonts/", "/webfonts/" }
                .Any(prefix => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }
}
