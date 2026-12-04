using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[RequireRolePermission("club-content")]
[Route("admin/posts")]
public class AdminPostsController : Controller
{
    private readonly AppDbContext _db;
    private readonly CloudinaryService _cloudinary;

    public AdminPostsController(AppDbContext db, CloudinaryService cloudinary)
    {
        _db = db;
        _cloudinary = cloudinary;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? keyword, int page = 1)
    {
        var query = _db.Posts.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(post => post.Title.Contains(keyword));
        var posts = await PagedList<Post>.CreateAsync(
            query.OrderByDescending(p => p.CreatedAt), page, 10, HttpContext.RequestAborted);
        ViewBag.Keyword = keyword;
        ViewBag.Page = posts.Page;
        ViewBag.TotalPages = posts.TotalPages;
        ViewBag.TotalCount = posts.TotalCount;
        return View(posts);
    }

    [HttpGet("create")]
    public IActionResult Create() => View(new Post());

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Post post, IFormFile? imageFile)
    {
        if (!ModelState.IsValid) return View(post);

        try
        {
            post.Title = post.Title ?? "";
            post.Content = post.Content ?? "";

            // Nếu admin không chọn ngày → dùng ngày hiện tại
            if (post.CreatedAt == default(DateTime))
            {
                post.CreatedAt = TimeHelper.NowVN();
            }

            post.ImageUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/posts");
            _db.Posts.Add(post);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Đã thêm bài viết.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", $"Lỗi: {ex.Message}");
            return View(post);
        }
    }

    [HttpGet("edit/{id}")]
    public async Task<IActionResult> Edit(int id)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post == null) return NotFound();
        return View(post);
    }

    [HttpPost("edit/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Post post, IFormFile? imageFile)
    {
        if (id != post.Id) return NotFound();
        if (!ModelState.IsValid) return View(post);

        var existing = await _db.Posts.FindAsync(id);
        if (existing == null) return NotFound();

        try
        {
            existing.Title = post.Title ?? "";
            existing.Content = post.Content ?? "";

            // Nếu admin để trống CreatedAt → giữ nguyên ngày cũ, KHÔNG ghi đè MinValue
            if (post.CreatedAt != default(DateTime))
                existing.CreatedAt = post.CreatedAt;

            if (imageFile != null && imageFile.Length > 0)
            {
                await _cloudinary.DeleteAsync(existing.ImageUrl);
                var newUrl = await _cloudinary.UploadAsync(imageFile, "clb-vo/posts");
                if (!string.IsNullOrEmpty(newUrl))
                    existing.ImageUrl = newUrl;
            }

            await _db.SaveChangesAsync();
            TempData["Success"] = "Đã cập nhật bài viết.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", $"Lỗi: {ex.Message}");
            return View(post);
        }
    }

    [HttpPost("delete/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post == null) return NotFound();

        await _cloudinary.DeleteAsync(post.ImageUrl);
        _db.Posts.Remove(post);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa bài viết.";
        return RedirectToAction(nameof(Index));
    }
}