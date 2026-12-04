using CLBVo.Data;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize(Roles = "Admin")]
[Route("admin/audit-log")]
public class AdminAuditLogController : Controller
{
    private readonly AppDbContext _db;

    public AdminAuditLogController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index(
        string? actionName, string? keyword, DateTime? fromDate, DateTime? toDate, int page = 1)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(actionName))
            query = query.Where(log => log.Action == actionName);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var search = keyword.Trim();
            query = query.Where(log =>
                (log.UserName != null && log.UserName.Contains(search))
                || log.EntityType.Contains(search)
                || (log.EntityId != null && log.EntityId.Contains(search))
                || (log.Details != null && log.Details.Contains(search)));
        }
        if (fromDate.HasValue)
            query = query.Where(log => log.CreatedAt >= fromDate.Value.Date);
        if (toDate.HasValue)
            query = query.Where(log => log.CreatedAt < toDate.Value.Date.AddDays(1));

        var logs = await PagedList<AuditLog>.CreateAsync(
            query.OrderByDescending(log => log.CreatedAt), page, 20, HttpContext.RequestAborted);

        ViewBag.ActionName = actionName;
        ViewBag.Keyword = keyword;
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
        ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
        ViewBag.Page = logs.Page;
        ViewBag.TotalPages = logs.TotalPages;
        ViewBag.TotalCount = logs.TotalCount;
        return View(logs);
    }
}
