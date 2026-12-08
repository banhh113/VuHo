using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin")]
[Route("admin/role-permissions")]
public class AdminRolePermissionsController : Controller
{
    private readonly AppDbContext _db;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IAuditService _auditService;

    public AdminRolePermissionsController(
        AppDbContext db, RoleManager<IdentityRole> roleManager, IAuditService auditService)
    {
        _db = db;
        _roleManager = roleManager;
        _auditService = auditService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? roleName)
    {
        var roles = await _roleManager.Roles
            .Where(role => role.Name != "Admin" && role.Name != "HLV")
            .OrderBy(role => role.Name)
            .Select(role => role.Name!)
            .ToListAsync();

        ViewBag.Roles = roles;
        if (string.IsNullOrWhiteSpace(roleName)) return View(new RolePermissionViewModel());

        if (!roles.Contains(roleName, StringComparer.Ordinal))
            return NotFound();

        var selectedPermissions = await _db.RolePermissions
            .Where(permission => permission.RoleName == roleName)
            .Select(permission => permission.PermissionKey)
            .ToListAsync();

        return View(new RolePermissionViewModel
        {
            RoleName = roleName,
            SelectedPermissions = selectedPermissions
        });
    }

    [HttpPost("{roleName}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string roleName, List<string>? selectedPermissions)
    {
        if (roleName is "Admin" or "HLV" || !await _roleManager.RoleExistsAsync(roleName))
            return NotFound();

        var validPermissions = (selectedPermissions ?? new List<string>())
            .Where(RolePermissionCatalog.Contains)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var existing = await _db.RolePermissions
            .Where(permission => permission.RoleName == roleName)
            .ToListAsync();
        _db.RolePermissions.RemoveRange(existing);
        _db.RolePermissions.AddRange(RolePermissionCatalog.All.Select(permission => new RolePermission
        {
            RoleName = roleName,
            PermissionKey = permission.Key,
            IsEnabled = validPermissions.Contains(permission.Key, StringComparer.Ordinal)
        }));
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        await _auditService.LogAsync("UpdatePermissions", "Role", roleName, "Cập nhật quyền chức năng.");

        TempData["Success"] = $"Đã cập nhật chức năng cho role {roleName}.";
        return RedirectToAction(nameof(Index), new { roleName });
    }
}
