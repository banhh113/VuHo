using CLBVo.Data;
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

        // BẮT BUỘC PHẢI CÓ SECRET TRONG CONFIG
        var secret = _config["JwtSecret"];
        if (string.IsNullOrEmpty(secret))
            return StatusCode(500, "Lỗi cấu hình: Chưa thiết lập JwtSecret.");

        var token = QrHelper.GenerateToken(member.Id, secret);
        var qrImage = QrHelper.GenerateQrBase64(token);

        return Json(new { image = qrImage, token = token });
    }

    [HttpGet("scan")]
    [Authorize(Roles = "Admin,Staff,HLV")]
    public IActionResult Scan()
    {
        return View();
    }

    [HttpPost("process")]
    [Authorize(Roles = "Admin,Staff,HLV")]
    [EnableRateLimiting("RegistrationPolicy")] // Chống spam quét
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessScan([FromBody] string token)
    {
        var secret = _config["JwtSecret"];
        if (string.IsNullOrEmpty(secret)) 
            return Json(new { success = false, message = "Lỗi cấu hình máy chủ." });

        // ValidSeconds = 60s. Nếu quét lại mã cũ quá 60s sẽ báo lỗi
        var (isValid, memberId) = QrHelper.ValidateToken(token, secret, 60);

        if (!isValid)
        {
            return Json(new { success = false, message = "Mã QR không hợp lệ hoặc đã hết hạn (quá 60 giây)." });
        }

        var member = await _db.Members.FindAsync(memberId);
        if (member == null) return Json(new { success = false, message = "Không tìm thấy hội viên." });

        // Chống điểm danh trùng trong ngày
        var today = TimeHelper.NowVN().Date;
        var existing = await _db.AttendanceRecords
            .FirstOrDefaultAsync(a => a.MemberId == memberId && a.CheckInTime.Date == today);

        if (existing != null)
        {
            return Json(new { success = false, message = $"{member.FullName} đã điểm danh hôm nay lúc {existing.CheckInTime:HH:mm}." });
        }

        _db.AttendanceRecords.Add(new AttendanceRecord
        {
            MemberId = memberId,
            CheckInTime = TimeHelper.NowVN(),
            Note = "Điểm danh bằng QR"
        });
        await _db.SaveChangesAsync();

        return Json(new { success = true, message = $"Điểm danh thành công cho {member.FullName}!" });
    }
}