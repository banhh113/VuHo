using CLBVo.Data;
using CLBVo.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CLBVo.ViewComponents;

public class SocialLinksViewComponent : ViewComponent
{
    public const string CacheKey = "social-links-active";

    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;

    public SocialLinksViewComponent(AppDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        try
        {
            var links = await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                return await _db.SocialLinks
                    .AsNoTracking()
                    .Where(s => s.IsActive)
                    .OrderBy(s => s.SortOrder)
                    .ThenBy(s => s.Id)
                    .ToListAsync();
            }) ?? new List<SocialLink>();

            return View(links);
        }
        catch (Exception ex)
        {
            // Nếu DB lỗi, không làm chết toàn bộ layout
            Console.WriteLine($"[WARN] SocialLinksViewComponent: {ex.Message}");
            return View(new List<SocialLink>());
        }
    }
}