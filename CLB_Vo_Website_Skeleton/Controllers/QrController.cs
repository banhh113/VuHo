using CLBVo.Data;
using CLBVo.Filters;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[Route("qr")]
public class QrController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IConfiguration _config;

    public QrController(AppDbContext db, UserManager<IdentityUser> userManager, IConfiguration config)
    {
        _db = db;
        _userManager = userManager;
        _config = config;
    }

    [HttpGet("my-code")]
    public async Task<IActionResult> MyCode()
    {
        var user = await _userManager.GetUserAsync(User);
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user!.Id);
        if (member == null) return NotFound("Không tìm thấy hồ sơ.");

        var secret = _config["JwtSecret"];
        if (string.IsNullOrEmpty(secret))
            return StatusCode(500, "Lỗi cấu hình: Chưa thiết lập JwtSecret.");

        var token = QrHelper.GenerateToken(member.Id, secret);
        var qrImage = QrHelper.GenerateQrBase64(token);

        return Json(new { image = qrImage, token = token });
    }

    [HttpGet("scan")]
    [RequireRolePermission("check-in")]
    public IActionResult Scan()
    {
        return View();
    }

    [HttpPost("process")]
    [RequireRolePermission("check-in")]
    [EnableRateLimiting("RegistrationPolicy")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessScan([FromBody] string token)
    {
        var secret = _config["JwtSecret"];
        if (string.IsNullOrEmpty(secret)) 
            return Json(new { success = false, message = "Lỗi cấu hình máy chủ." });

        var (isValid, memberId) = QrHelper.ValidateToken(token, secret, 60);

        if (!isValid)
        {
            return Json(new { success = false, message = "Mã QR không hợp lệ hoặc đã hết hạn (quá 60 giây)." });
        }

        var member = await _db.Members.FindAsync(memberId);
        if (member == null) return Json(new { success = false, message = "Không tìm thấy hội viên." });

        // 1. Chống điểm danh trùng trong ngày
        var today = TimeHelper.NowVN().Date;
        var existing = await _db.AttendanceRecords
            .FirstOrDefaultAsync(a => a.MemberId == memberId && a.CheckInTime.Date == today);

        if (existing != null)
        {
            return Json(new { success = false, message = $"{member.FullName} đã điểm danh hôm nay lúc {existing.CheckInTime:HH:mm}." });
        }

        // 2. Tìm gói tập đang hoạt động của Võ sinh
        var activeSub = await _db.MemberSubscriptions
            .Include(s => s.Package)
            .Where(s => s.MemberId == memberId && s.Status == SubscriptionStatus.Active)
            .OrderByDescending(s => s.EndDate) // Ưu tiên gói sắp hết hạn trước
            .FirstOrDefaultAsync();

        if (activeSub == null)
        {
            return Json(new { success = false, message = $"{member.FullName} chưa có gói tập nào đang hoạt động." });
        }

        // 3. Kiểm tra hạn sử dụng
        if (activeSub.EndDate.Date < today)
        {
            activeSub.Status = SubscriptionStatus.Expired;
            await _db.SaveChangesAsync();
            return Json(new { success = false, message = $"Gói tập '{activeSub.Package?.Name}' của {member.FullName} đã hết hạn vào ngày {activeSub.EndDate:dd/MM/yyyy}." });
        }

        // 4. Kiểm tra số buổi còn lại
        if (activeSub.RemainingSessions <= 0)
        {
            return Json(new { success = false, message = $"Gói tập '{activeSub.Package?.Name}' của {member.FullName} đã hết số buổi." });
        }

        // 5. Thực hiện trừ buổi và ghi nhận điểm danh (Dùng Transaction để đảm bảo an toàn)
        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            activeSub.RemainingSessions -= 1;
            
            // Nếu trừ xong mà hết buổi thì đánh dấu hết hạn
            if (activeSub.RemainingSessions == 0)
            {
                activeSub.Status = SubscriptionStatus.Expired;
            }

            _db.AttendanceRecords.Add(new AttendanceRecord
            {
                MemberId = memberId,
                MemberSubscriptionId = activeSub.Id,
                CheckInTime = TimeHelper.NowVN(),
                Note = $"Điểm danh QR. Gói: {activeSub.Package?.Name}"
            });

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            return Json(new { 
                success = true, 
                message = $"Điểm danh thành công cho {member.FullName}. Còn lại: {activeSub.RemainingSessions} buổi." 
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            return Json(new { success = false, message = "Lỗi hệ thống khi điểm danh: " + ex.Message });
        }
    }
}