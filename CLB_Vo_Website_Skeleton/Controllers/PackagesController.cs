using CLBVo.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Route("goi-tap")]
public class PackagesController : Controller
{
    private readonly AppDbContext _db;

    public PackagesController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var packages = await _db.TrainingPackages
            .Where(p => p.IsActive)
            .OrderBy(p => p.SortOrder)
            .ToListAsync();

        return View(packages);
    }
}