using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Filters;
using CLBVo.ViewModels;
using CLBVo.ViewModels.AdminClasses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Xml.Linq;

namespace CLBVo.Controllers;

[RequireCurrentPolicies]
public class HomeController : Controller
{
    private readonly AppDbContext _db;

    public HomeController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
{
    // Filter ở DB thay vì load toàn bộ rồi filter trong memory
    var boxingMembers = await _db.Members.AsNoTracking()
        .Where(m => m.IsPublic && m.Category == "Boxing")
        .OrderBy(m => m.Id)
        .ToListAsync();

    var kickboxingMembers = await _db.Members.AsNoTracking()
        .Where(m => m.IsPublic && m.Category == "Kickboxing")
        .OrderBy(m => m.Id)
        .ToListAsync();

    var coaches = await _db.Members.AsNoTracking()
        .Where(m => m.IsPublic && m.Category == "HLV")
        .OrderBy(m => m.Id)
        .ToListAsync();

    var assistantCoaches = await _db.Members.AsNoTracking()
        .Where(m => m.IsPublic && m.Category == "Trợ giảng")
        .OrderBy(m => m.Id)
        .ToListAsync();

    // Chỉ lấy cột Medal để đếm (không tải cả bảng)
    var resultMedals = await _db.TournamentResults.AsNoTracking()
        .Where(r => !r.MemberId.HasValue || (r.Member != null && r.Member.IsPublic))
        .Select(r => r.Medal)
        .ToListAsync();

    var goldCount = resultMedals.Count(m => MedalHelper.GetMedalType(m) == "gold");
    var silverCount = resultMedals.Count(m => MedalHelper.GetMedalType(m) == "silver");
    var bronzeCount = resultMedals.Count(m => MedalHelper.GetMedalType(m) == "bronze");

    if (!resultMedals.Any())
    {
        var legacyMedals = await _db.Achievements.AsNoTracking().Select(a => a.Medal).ToListAsync();
        goldCount = legacyMedals.Count(m => MedalHelper.GetMedalType(m) == "gold");
        silverCount = legacyMedals.Count(m => MedalHelper.GetMedalType(m) == "silver");
        bronzeCount = legacyMedals.Count(m => MedalHelper.GetMedalType(m) == "bronze");
    }

    var tournamentCount = await _db.Tournaments.AsNoTracking().CountAsync();

    // Lớp đang hoạt động ở trang chủ: chỉ dữ liệu công khai, không lộ danh sách võ sinh.
    // Hôm nay tính theo giờ Việt Nam (server Render chạy UTC).
    var todayVn = TimeHelper.NowVN().Date;
    var activeClassesRaw = await _db.ClassSchedules.AsNoTracking()
        .Where(c => c.IsActive && c.Status == ClassStatus.Active)
        .Select(c => new HomeClassCardViewModel
        {
            Id = c.Id,
            Name = c.Name,
            ClassCode = c.ClassCode,
            Discipline = c.Discipline,
            CoachName = c.CoachName,
            DayOfWeek = c.DayOfWeek,
            StartTime = c.StartTime,
            EndTime = c.EndTime,
            LocationName = c.ClubLocation != null ? c.ClubLocation.Name : null,
            EnrolledCount = c.Enrollments.Count(e => e.Status == "Active"),
            Capacity = c.Capacity,
            IsToday = c.DayOfWeek == (DayOfWeek)todayVn.DayOfWeek
        })
        .ToListAsync();
    // Lớp học hôm nay lên trước; còn lại theo thứ/giờ. Sắp xếp trong bộ nhớ vì
    // TimeSpan không ORDER BY được ở tầng DB (SQLite test) — danh sách chỉ tối đa 12.
    var activeClasses = activeClassesRaw
        .OrderByDescending(c => c.IsToday)
        .ThenBy(c => c.DayOfWeek)
        .ThenBy(c => c.StartTime)
        .ThenBy(c => c.Name)
        .Take(12)
        .ToList();

    var topAchievements = await _db.TournamentResults
        .AsNoTracking()
        .Include(r => r.Tournament)
        .Where(r => !string.IsNullOrEmpty(r.Medal)
            && (!r.MemberId.HasValue || (r.Member != null && r.Member.IsPublic)))
        .OrderByDescending(r => r.Tournament!.Year)
        .ThenByDescending(r => r.Id)
        .Take(6)
        .ToListAsync();

    var vm = new HomeViewModel
    {
        Posts = await _db.Posts.AsNoTracking().OrderByDescending(p => p.CreatedAt).Take(6).ToListAsync(),
        BoxingMembers = boxingMembers,
        KickboxingMembers = kickboxingMembers,
        Coaches = coaches,
        AssistantCoaches = assistantCoaches,
        Events = await _db.Events.AsNoTracking().Where(e => e.EventDate >= TimeHelper.NowVN()).OrderBy(e => e.EventDate).Take(5).ToListAsync(),
        Gallery = await _db.GalleryImages.AsNoTracking().OrderByDescending(g => g.CreatedAt).ToListAsync(),

        GoldCount = goldCount,
        SilverCount = silverCount,
        BronzeCount = bronzeCount,
        TournamentCount = tournamentCount,

        TopAchievements = topAchievements,

        LatestTournaments = await _db.Tournaments.AsNoTracking()
            .OrderByDescending(t => t.Year)
            .ThenByDescending(t => t.Id)
            .Take(3)
            .ToListAsync(),

        ClubInfo = await _db.ClubInfos.AsNoTracking().FirstOrDefaultAsync(),

        TimeSlots = await _db.TimeSlots
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Id)
            .ToListAsync(),

        ClubLocations = await _db.ClubLocations
            .AsNoTracking()
            .Where(l => l.IsActive)
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .ToListAsync(),

        ActiveClasses = activeClasses
    };

    return View(vm);
}
    // ==================== API: MEMBER DATA (cho modal) ====================
    [HttpGet("/members/{id:int}/data")]
    public async Task<IActionResult> MemberData(int id)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == id && m.IsPublic);
        if (member == null) return NotFound();

        var achievements = await _db.TournamentResults
            .Include(r => r.Tournament)
            .Where(r => r.MemberId == id)
            .OrderByDescending(r => r.Tournament!.Year)
            .ThenByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.Medal,
                r.Category,
                r.Note,
                TournamentName = r.Tournament != null ? r.Tournament.Name : r.TournamentNameText,
                Year = r.Tournament != null ? r.Tournament.Year : (int?)null,
                Location = r.Tournament != null ? r.Tournament.Location : null
            })
            .ToListAsync();

        return Json(new
        {
            member = new
            {
                member.Id,
                member.FullName,
                member.Role,
                member.Category,
                member.Description,
                member.AvatarUrl
            },
            achievements
        });
    }

    [HttpGet("/news/{id:int}")]
    public async Task<IActionResult> PostDetail(int id)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post == null) return NotFound();

        ViewData["Description"] = SeoHelper.Excerpt(post.Content, 160);
        if (!string.IsNullOrEmpty(post.ImageUrl)) ViewData["OgImage"] = CloudinaryUrl.Optimize(post.ImageUrl, 1200);
        return View(post);
    }

    [HttpGet("/events/{id:int}")]
    public async Task<IActionResult> EventDetail(int id)
    {
        var ev = await _db.Events.FindAsync(id);
        if (ev == null) return NotFound();

        var evIntro = $"{ev.Title} — {ev.EventDate:dd/MM/yyyy}";
        if (!string.IsNullOrWhiteSpace(ev.Location)) evIntro += $" tại {ev.Location}";
        ViewData["Description"] = SeoHelper.Excerpt(evIntro + ". " + ev.Description, 160);
        if (!string.IsNullOrEmpty(ev.ImageUrl)) ViewData["OgImage"] = CloudinaryUrl.Optimize(ev.ImageUrl, 1200);
        return View(ev);
    }

    [HttpGet("/members/{id:int}")]
    public async Task<IActionResult> MemberDetail(int id)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == id && m.IsPublic);
        if (member == null) return NotFound();

        ViewData["Description"] = SeoHelper.Excerpt($"{member.FullName} — {member.Role} tại CLB Vũ Hổ. {member.Description}", 160);
        if (!string.IsNullOrEmpty(member.AvatarUrl)) ViewData["OgImage"] = CloudinaryUrl.Optimize(member.AvatarUrl, 800);

        ViewBag.Achievements = await _db.TournamentResults
            .Include(r => r.Tournament)
            .Where(r => r.MemberId == id)
            .OrderByDescending(r => r.Tournament!.Year)
            .ThenByDescending(r => r.Id)
            .ToListAsync();

        return View(member);
    }

    [HttpGet("/about")]
    public async Task<IActionResult> About()
    {
        var info = await _db.ClubInfos.FirstOrDefaultAsync();
        return View(info);
    }

    [HttpGet("/thanh-tich")]
    public async Task<IActionResult> Tournaments()
    {
        var list = await _db.Tournaments
            .AsNoTracking()
            .OrderByDescending(t => t.Year)
            .ThenBy(t => t.Name)
            .Include(t => t.Results)
            .ToListAsync();

        var publicMemberIds = await _db.Members.AsNoTracking()
            .Where(member => member.IsPublic)
            .Select(member => member.Id)
            .ToHashSetAsync();
        foreach (var tournament in list)
            tournament.Results = tournament.Results
                .Where(result => !result.MemberId.HasValue || publicMemberIds.Contains(result.MemberId.Value))
                .ToList();

        var allResults = list.SelectMany(t => t.Results).ToList();
        ViewData["Description"] = "Huy chương và thành tích thi đấu của CLB võ thuật Vũ Hổ qua các giải đấu.";

        // Dùng MedalHelper để phân loại
        var goldCount = allResults.Count(r => MedalHelper.GetMedalType(r.Medal) == "gold");
        var silverCount = allResults.Count(r => MedalHelper.GetMedalType(r.Medal) == "silver");
        var bronzeCount = allResults.Count(r => MedalHelper.GetMedalType(r.Medal) == "bronze");

        if (!list.Any())
        {
            var achievements = await _db.Achievements.ToListAsync();
            goldCount = achievements.Count(a => MedalHelper.GetMedalType(a.Medal) == "gold");
            silverCount = achievements.Count(a => MedalHelper.GetMedalType(a.Medal) == "silver");
            bronzeCount = achievements.Count(a => MedalHelper.GetMedalType(a.Medal) == "bronze");
        }

        var vm = new TournamentsViewModel
        {
            Tournaments = list,
            GoldCount = goldCount,
            SilverCount = silverCount,
            BronzeCount = bronzeCount,
            TotalResults = allResults.Count
        };
        return View(vm);
    }

    [HttpGet("/thanh-tich/{id:int}")]
    public async Task<IActionResult> TournamentDetail(int id)
    {
        var tournament = await _db.Tournaments
            .Include(t => t.Results)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (tournament == null) return NotFound();

        var publicMemberIds = await _db.Members.AsNoTracking()
            .Where(member => member.IsPublic)
            .Select(member => member.Id)
            .ToHashSetAsync();
        tournament.Results = tournament.Results
            .Where(result => !result.MemberId.HasValue || publicMemberIds.Contains(result.MemberId.Value))
            .ToList();

        var tIntro = $"{tournament.Name} {tournament.Year}";
        if (!string.IsNullOrWhiteSpace(tournament.Location)) tIntro += $" tại {tournament.Location}";
        ViewData["Description"] = SeoHelper.Excerpt(tIntro + " — thành tích của CLB Vũ Hổ. " + tournament.Description, 160);
        if (!string.IsNullOrEmpty(tournament.ImageUrl)) ViewData["OgImage"] = CloudinaryUrl.Optimize(tournament.ImageUrl, 1200);
        return View(tournament);
    }

    // ==================== SEO: robots.txt & sitemap.xml ====================
    [HttpGet("/robots.txt")]
    public IActionResult Robots()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var sb = new StringBuilder();
        sb.AppendLine("User-agent: *");
        sb.AppendLine("Disallow: /admin");
        sb.AppendLine("Disallow: /account");
        sb.AppendLine("Disallow: /portal");
        sb.AppendLine("Disallow: /api");
        sb.AppendLine("Disallow: /dang-ky/tra-cuu");
        sb.AppendLine("Disallow: /dang-ky/cam-on");
        sb.AppendLine($"Sitemap: {baseUrl}/sitemap.xml");
        return Content(sb.ToString(), "text/plain", Encoding.UTF8);
    }

    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Sitemap()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = new List<XElement>();

        void Add(string path, DateTime? lastMod = null)
        {
            var el = new XElement(ns + "url", new XElement(ns + "loc", baseUrl + path));
            if (lastMod.HasValue) el.Add(new XElement(ns + "lastmod", lastMod.Value.ToString("yyyy-MM-dd")));
            urls.Add(el);
        }

        Add("/");
        Add("/about");
        Add("/thanh-tich");
        Add("/dang-ky");

        foreach (var p in await _db.Posts.AsNoTracking().OrderByDescending(p => p.CreatedAt).Select(p => new { p.Id, p.CreatedAt }).ToListAsync())
            Add($"/news/{p.Id}", p.CreatedAt);
        foreach (var e in await _db.Events.AsNoTracking().OrderByDescending(e => e.EventDate).Select(e => new { e.Id, e.EventDate }).ToListAsync())
            Add($"/events/{e.Id}", e.EventDate);
        foreach (var t in await _db.Tournaments.AsNoTracking().OrderByDescending(t => t.Year).Select(t => t.Id).ToListAsync())
            Add($"/thanh-tich/{t}");
        foreach (var m in await _db.Members.AsNoTracking().Where(m => m.IsPublic).OrderBy(m => m.Id).Select(m => m.Id).ToListAsync())
            Add($"/members/{m}");

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement(ns + "urlset", urls));
        return Content(doc.Declaration + Environment.NewLine + doc.Root, "application/xml", Encoding.UTF8);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
