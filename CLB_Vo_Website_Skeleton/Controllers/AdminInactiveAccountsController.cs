using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin,Staff")]
[Route("admin/users/inactive")]
public class AdminInactiveAccountsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IRolePermissionService _permissionService;

    public AdminInactiveAccountsController(
        AppDbContext db,
        UserManager<IdentityUser> userManager,
        IRolePermissionService permissionService)
    {
        _db = db;
        _userManager = userManager;
        _permissionService = permissionService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")
            && !await _permissionService.HasPermissionAsync(User, "training-management", cancellationToken))
        {
            return Forbid();
        }

        var cutoff = TimeHelper.NowVN().AddMonths(-3);
        var activityRows = await _db.UserActivities
            .AsNoTracking()
            .Where(activity => activity.LastLoginAt < cutoff)
            .OrderBy(activity => activity.LastLoginAt)
            .ToListAsync(cancellationToken);

        var ids = activityRows.Select(activity => activity.UserId).ToArray();
        var users = await _userManager.Users
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, cancellationToken);

        var model = new List<InactiveAccountViewModel>(activityRows.Count);
        foreach (var activity in activityRows)
        {
            if (!users.TryGetValue(activity.UserId, out var user))
                continue;

            var roles = await _userManager.GetRolesAsync(user);
            model.Add(new InactiveAccountViewModel
            {
                Email = user.Email ?? user.UserName ?? activity.UserId,
                RoleNames = roles.Count == 0 ? "Chưa phân quyền" : string.Join(", ", roles),
                LastLoginAt = activity.LastLoginAt,
                InactiveDays = Math.Max(0, (TimeHelper.NowVN().Date - activity.LastLoginAt.Date).Days)
            });
        }

        return View(model);
    }
}
