using System.Security.Claims;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using CLBVo.Services;
using CLBVo.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Controllers;

public class PolicyController : Controller
{
    private readonly AppDbContext _db;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;

    public PolicyController(AppDbContext db, IAuditService auditService, IConfiguration configuration)
    {
        _db = db;
        _auditService = auditService;
        _configuration = configuration;
    }

    [AllowAnonymous]
    [HttpGet("/chinh-sach-bao-mat")]
    public IActionResult Privacy()
    {
        ViewBag.PolicyVersion = PolicyVersionHelper.GetCurrent(_configuration);
        return View();
    }

    [AllowAnonymous]
    [HttpGet("/dieu-khoan")]
    public IActionResult Terms()
    {
        ViewBag.PolicyVersion = PolicyVersionHelper.GetCurrent(_configuration);
        return View();
    }

    [Authorize(Roles = "Member")]
    [HttpGet("/dong-y-chinh-sach")]
    public async Task<IActionResult> Accept()
    {
        var memberId = await GetCurrentMemberIdAsync();
        if (!memberId.HasValue) return RedirectToAction("Index", "MemberPortal");

        var version = PolicyVersionHelper.GetCurrent(_configuration);
        if (await HasCurrentAcceptancesAsync(memberId.Value, version))
            return RedirectToAction("Index", "MemberPortal");

        SetCurrentVersions(version);
        return View(new PolicyAcceptanceInputModel());
    }

    [Authorize(Roles = "Member")]
    [HttpPost("/dong-y-chinh-sach")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(PolicyAcceptanceInputModel model)
    {
        var memberId = await GetCurrentMemberIdAsync();
        if (!memberId.HasValue) return RedirectToAction("Index", "MemberPortal");

        if (!model.AcceptPrivacyPolicy)
            ModelState.AddModelError(nameof(model.AcceptPrivacyPolicy), "Bạn cần đồng ý với Chính sách bảo mật.");
        if (!model.AcceptTermsOfService)
            ModelState.AddModelError(nameof(model.AcceptTermsOfService), "Bạn cần đồng ý với Điều khoản sử dụng.");

        if (!ModelState.IsValid)
        {
            SetCurrentVersions(PolicyVersionHelper.GetCurrent(_configuration));
            return View(model);
        }

        var acceptedAt = TimeHelper.NowVN();
        var policyVersion = PolicyVersionHelper.GetCurrent(_configuration);
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var acceptedByName = await _db.Members
            .Where(member => member.Id == memberId.Value)
            .Select(member => member.FullName)
            .FirstAsync(HttpContext.RequestAborted);
        if (!await HasConsentAsync(memberId.Value, ConsentTypes.DataProcessing, policyVersion))
        {
            _db.ConsentRecords.Add(new ConsentRecord
            {
                MemberId = memberId.Value,
                UserId = user,
                Type = ConsentTypes.DataProcessing,
                PolicyVersion = policyVersion,
                AcceptedAt = acceptedAt,
                AcceptedByName = acceptedByName,
                Ip = ipAddress
            });
        }
        if (!await HasConsentAsync(memberId.Value, ConsentTypes.Waiver, policyVersion))
        {
            _db.ConsentRecords.Add(new ConsentRecord
            {
                MemberId = memberId.Value,
                UserId = user,
                Type = ConsentTypes.Waiver,
                PolicyVersion = policyVersion,
                AcceptedAt = acceptedAt,
                AcceptedByName = acceptedByName,
                Ip = ipAddress
            });
        }

        await _db.SaveChangesAsync();
        await _auditService.LogAsync(
            "PolicyAccepted",
            "Member",
            memberId.Value.ToString(),
            $"Đã đồng ý xử lý dữ liệu và điều khoản phiên bản {policyVersion}.");

        TempData["Success"] = "Đã ghi nhận xác nhận chính sách.";
        return RedirectToAction("Index", "MemberPortal");
    }

    private async Task<int?> GetCurrentMemberIdAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return null;
        return await _db.Members
            .Where(member => member.UserId == userId)
            .Select(member => (int?)member.Id)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);
    }

    private async Task<bool> HasCurrentAcceptancesAsync(int memberId, string version) =>
        await HasConsentAsync(memberId, ConsentTypes.DataProcessing, version)
        && await HasConsentAsync(memberId, ConsentTypes.Waiver, version);

    private Task<bool> HasConsentAsync(int memberId, string consentType, string version) =>
        _db.ConsentRecords.AnyAsync(consent =>
            consent.MemberId == memberId
            && consent.ConsentType == consentType
            && consent.PolicyVersion == version,
            HttpContext.RequestAborted);

    private void SetCurrentVersions(string version)
    {
        ViewBag.PrivacyPolicyVersion = version;
        ViewBag.TermsOfServiceVersion = version;
    }
}
