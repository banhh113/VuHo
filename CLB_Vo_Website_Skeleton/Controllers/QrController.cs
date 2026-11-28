using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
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

    // 1. Dành cho Võ sinh: Lấy mã QR mới (trả về JSON)
    [HttpGet("my-code")]
    public async Task<IActionResult> MyCode()
    {
        var user = await _userManager.GetUserAsync(User);
        var member = await _db.Members.FirstOrDefaultAsync(m => m.UserId == user!.Id);
        if (member == null) return NotFound("Không tìm thấy hồ sơ.");

        var secret = _config["JwtSecret"] ?? "CLB_VU_HO_SECRET_2026";
        var token = QrHelper.GenerateToken(member.Id, secret);
        var qrImage = QrHelper.GenerateQrBase64(token);

        return Json(new { image = qrImage, token = token });
    }

    // 2. Trang quét QR dành cho Admin/HLV
    [HttpGet("scan")]
    [Authorize(Roles = "Admin,Staff,HLV")]
    public IActionResult Scan()
    {
        return View();
    }

    // 3. Xử lý khi quét được mã (AJAX POST)
    [HttpPost("process")]
    [Authorize(Roles = "Admin,Staff,HLV")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessScan([FromBody] string token)
    {
        var secret = _config["JwtSecret"] ?? "CLB_VU_HO_SECRET_2026";
        var (isValid, memberId) = QrHelper.ValidateToken(token, secret);

        if (!isValid)
        {
            return Json(new { success = false, message = "Mã QR không hợp lệ hoặc đã hết hạn (quá 60 giây)." });
        }

        var member = await _db.Members.FindAsync(memberId);
        if (member == null)
        {
            return Json(new { success = false, message = "Không tìm thấy hội viên này." });
        }

        // Kiểm tra xem hôm nay đã điểm danh chưa
        var today = TimeHelper.NowVN().Date;
        var existing = await _db.AttendanceRecords
            .FirstOrDefaultAsync(a => a.MemberId == memberId && a.CheckInTime.Date == today);

        if (existing != null)
        {
            return Json(new { success = false, message = $"Hội viên {member.FullName} đã điểm danh hôm nay lúc {existing.CheckInTime:HH:mm}." });
        }

        // Ghi nhận điểm danh
        var record = new AttendanceRecord
        {
            MemberId = memberId,
            CheckInTime = TimeHelper.NowVN(),
            Note = "Điểm danh bằng QR"
        };
        _db.AttendanceRecords.Add(record);
        await _db.SaveChangesAsync();

        return Json(new { success = true, message = $"Điểm danh thành công cho {member.FullName}!", memberName = member.FullName });
    }

    public class TokenDto
    {
        public string Token { get; set; } = "";
    }
}