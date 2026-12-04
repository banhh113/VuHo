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
[RequireRolePermission("payment-management")]
[Route("admin/bank-accounts")]
public class AdminBankAccountsController : Controller
{
    private readonly AppDbContext _db;
    private readonly CloudinaryService _cloudinary;

    public AdminBankAccountsController(AppDbContext db, CloudinaryService cloudinary)
    {
        _db = db;
        _cloudinary = cloudinary;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var accounts = await _db.BankAccounts
            .OrderByDescending(account => account.IsActive)
            .ThenBy(account => account.BankName)
            .ToListAsync();
        return View(accounts);
    }

    [HttpGet("create")]
    public IActionResult Create() => View(new BankAccount());

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BankAccount model, IFormFile? qrImage)
    {
        if (!ModelState.IsValid) return View(model);

        model.Id = 0;
        model.QrImageUrl = null;
        model.CreatedAt = TimeHelper.NowVN();
        model.IsActive = !await _db.BankAccounts.AnyAsync();
        if (qrImage is { Length: > 0 })
            model.QrImageUrl = await _cloudinary.UploadAsync(qrImage, "clb-vo/bank-qr");

        _db.BankAccounts.Add(model);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Đã thêm tài khoản ngân hàng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("edit/{id:int}")]
    public async Task<IActionResult> Edit(int id)
    {
        var account = await _db.BankAccounts.FindAsync(id);
        if (account == null) return NotFound();
        return View(account);
    }

    [HttpPost("edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BankAccount model, IFormFile? qrImage)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid) return View(model);

        var account = await _db.BankAccounts.FindAsync(id);
        if (account == null) return NotFound();

        account.BankCode = model.BankCode.Trim();
        account.BankName = model.BankName.Trim();
        account.AccountNumber = model.AccountNumber.Trim();
        account.AccountName = model.AccountName.Trim();
        if (qrImage is { Length: > 0 })
        {
            var newQrImageUrl = await _cloudinary.UploadAsync(qrImage, "clb-vo/bank-qr");
            if (!string.IsNullOrEmpty(newQrImageUrl))
            {
                var previousQrImageUrl = account.QrImageUrl;
                account.QrImageUrl = newQrImageUrl;
                await _db.SaveChangesAsync();
                await DeleteQrImageIfUnusedAsync(previousQrImageUrl);
                TempData["Success"] = "Đã cập nhật tài khoản và ảnh mã QR.";
                return RedirectToAction(nameof(Index));
            }
        }

        await _db.SaveChangesAsync();

        TempData["Success"] = "Đã cập nhật tài khoản ngân hàng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("activate/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(int id)
    {
        var account = await _db.BankAccounts.FindAsync(id);
        if (account == null) return NotFound();

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var activeAccounts = await _db.BankAccounts.Where(item => item.IsActive).ToListAsync();
        foreach (var activeAccount in activeAccounts)
            activeAccount.IsActive = false;
        await _db.SaveChangesAsync();

        account.IsActive = true;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Success"] = "Đã chọn tài khoản dùng cho thanh toán QR.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("delete/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var account = await _db.BankAccounts.FindAsync(id);
        if (account == null) return NotFound();

        var nextActiveAccount = account.IsActive
            ? await _db.BankAccounts.Where(item => item.Id != id).OrderBy(item => item.Id).FirstOrDefaultAsync()
            : null;

        await using var transaction = await _db.Database.BeginTransactionAsync();
        account.IsActive = false;
        await _db.SaveChangesAsync();

        if (nextActiveAccount != null)
        {
            nextActiveAccount.IsActive = true;
            await _db.SaveChangesAsync();
        }

        _db.BankAccounts.Remove(account);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        await DeleteQrImageIfUnusedAsync(account.QrImageUrl);

        TempData["Success"] = "Đã xóa tài khoản ngân hàng.";
        return RedirectToAction(nameof(Index));
    }

    private async Task DeleteQrImageIfUnusedAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return;

        var isUsedByPayment = await _db.PackagePayments
            .AnyAsync(payment => payment.QrImageUrl == imageUrl);
        if (!isUsedByPayment)
            await _cloudinary.DeleteAsync(imageUrl);
    }
}
