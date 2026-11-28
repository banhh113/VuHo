using CLBVo.Data;
using CLBVo.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

[Authorize]
[Route("thanh-toan")]
public class PaymentController : Controller
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public PaymentController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    // Trang hiển thị mã QR thanh toán cho Gói tập
    [HttpGet("goi-tap/{packageId}")]
    public async Task<IActionResult> PayPackage(int packageId)
    {
        var package = await _db.TrainingPackages.FindAsync(packageId);
        if (package == null) return NotFound();

        var bankId = _config["BankSettings:BankId"] ?? "";
        var accountNo = _config["BankSettings:AccountNo"] ?? "";
        var accountName = _config["BankSettings:AccountName"] ?? "";

        if (string.IsNullOrEmpty(bankId) || string.IsNullOrEmpty(accountNo))
        {
            TempData["Error"] = "Cấu hình ngân hàng chưa được thiết lập.";
            return RedirectToAction("Index", "Packages");
        }

        // Tạo nội dung chuyển khoản (Không dấu)
        var description = $"THANH TOAN GOI TAP #{packageId}";
        
        // Tạo URL ảnh QR
        var qrUrl = VietQrHelper.GenerateQrUrl(bankId, accountNo, accountName, package.PricePerMonth, description);

        ViewBag.Package = package;
        ViewBag.QrUrl = qrUrl;
        ViewBag.BankId = bankId;
        ViewBag.AccountNo = accountNo;
        ViewBag.AccountName = accountName;
        ViewBag.Description = description;

        return View();
    }
}