using CLBVo.Data;
using CLBVo.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.ViewComponents;

public class ClubInfoViewComponent : ViewComponent
{
    private readonly AppDbContext _db;
    public ClubInfoViewComponent(AppDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        // Truy vấn nằm ở component (không query DB trong .cshtml nữa để view thuần hiển thị).
        // Chịu lỗi DB như SocialLinksViewComponent: DB lỗi thì trả dữ liệu rỗng thay vì vỡ layout.
        try
        {
            var info = await _db.ClubInfos.AsNoTracking().FirstOrDefaultAsync();
            var locations = await _db.ClubLocations
                .AsNoTracking()
                .Where(location => location.IsActive)
                .OrderBy(location => location.SortOrder)
                .ThenBy(location => location.Id)
                .ToListAsync();

            return View(new ClubInfoFooterViewModel(info, locations));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[WARN] ClubInfoViewComponent: {ex.Message}");
            return View(new ClubInfoFooterViewModel(null, new List<ClubLocation>()));
        }
    }

    /// <summary>Dữ liệu footer: thông tin CLB + danh sách cơ sở đang hoạt động (đã sắp xếp).</summary>
    public sealed record ClubInfoFooterViewModel(ClubInfo? Info, List<ClubLocation> Locations);
}
