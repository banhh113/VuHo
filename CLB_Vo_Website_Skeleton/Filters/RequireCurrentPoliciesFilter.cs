using System.Security.Claims;
using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Filters;

public class RequireCurrentPoliciesFilter : IAsyncActionFilter
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;

    public RequireCurrentPoliciesFilter(AppDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (!user.IsInRole("Member"))
        {
            await next();
            return;
        }

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            context.Result = new ChallengeResult();
            return;
        }

        var memberId = await _db.Members
            .Where(member => member.UserId == userId)
            .Select(member => (int?)member.Id)
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (!memberId.HasValue)
        {
            await next();
            return;
        }

        var policyVersion = PolicyVersionHelper.GetCurrent(_configuration);
        var hasCurrentDataProcessing = await _db.ConsentRecords.AnyAsync(consent =>
            consent.MemberId == memberId.Value
            && consent.ConsentType == ConsentTypes.DataProcessing
            && consent.PolicyVersion == policyVersion,
            context.HttpContext.RequestAborted);
        var hasCurrentWaiver = await _db.ConsentRecords.AnyAsync(consent =>
            consent.MemberId == memberId.Value
            && consent.ConsentType == ConsentTypes.Waiver
            && consent.PolicyVersion == policyVersion,
            context.HttpContext.RequestAborted);

        if (!hasCurrentDataProcessing || !hasCurrentWaiver)
        {
            context.Result = new RedirectResult("/dong-y-chinh-sach");
            return;
        }

        await next();
    }
}
