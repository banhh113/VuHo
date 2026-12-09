using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public sealed record DiscountQuoteResult(
    bool IsValid,
    string? Error,
    int? DiscountCodeId,
    string? Code,
    decimal DiscountAmount,
    decimal FinalAmount);

public sealed class DiscountService
{
    private readonly AppDbContext _db;

    public DiscountService(AppDbContext db) => _db = db;

    public async Task<DiscountQuoteResult> QuoteAsync(
        string? rawCode,
        decimal subtotal,
        string userId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
            return Valid(null, null, 0, subtotal);
        if (subtotal <= 0 || string.IsNullOrWhiteSpace(userId))
            return Invalid("Đơn hàng chưa đủ điều kiện áp dụng mã.", subtotal);

        var codeText = rawCode.Trim().ToUpperInvariant();
        var code = await _db.DiscountCodes.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Code == codeText, cancellationToken);
        if (code == null || !code.IsActive)
            return Invalid("Mã giảm giá không tồn tại hoặc đang tạm ngừng.", subtotal);

        var now = TimeHelper.NowVN();
        if (now < code.StartsAt || now >= code.EndsAt)
            return Invalid("Mã giảm giá chưa bắt đầu hoặc đã hết hạn.", subtotal);
        if (code.MinimumOrderAmount.HasValue && subtotal < code.MinimumOrderAmount.Value)
            return Invalid($"Đơn hàng cần đạt tối thiểu {code.MinimumOrderAmount.Value:N0}đ.", subtotal);

        var reservationCutoff = now.AddHours(-24);
        var activeRedemptions = _db.DiscountRedemptions.AsNoTracking()
            .Where(redemption => redemption.DiscountCodeId == code.Id
                && redemption.ReversedAt == null
                && (redemption.Status == DiscountRedemptionStatus.Redeemed
                    || (redemption.Status == DiscountRedemptionStatus.Reserved && redemption.ReservedAt >= reservationCutoff)));
        if (code.TotalRedemptionLimit.HasValue
            && await activeRedemptions.CountAsync(cancellationToken) >= code.TotalRedemptionLimit.Value)
            return Invalid("Mã giảm giá đã hết lượt sử dụng.", subtotal);

        if (code.PerMemberRedemptionLimit.HasValue
            && await activeRedemptions.CountAsync(redemption => redemption.RedeemedByUserId == userId, cancellationToken)
                >= code.PerMemberRedemptionLimit.Value)
            return Invalid("Bạn đã sử dụng mã này đủ số lần cho phép.", subtotal);

        var amount = code.Type == DiscountType.Percentage
            ? decimal.Floor(subtotal * code.Value / 100m)
            : code.Value;
        if (code.MaximumDiscountAmount.HasValue)
            amount = Math.Min(amount, code.MaximumDiscountAmount.Value);
        amount = Math.Clamp(amount, 0, subtotal);
        return Valid(code.Id, code.Code, amount, subtotal - amount);
    }

    public async Task<DiscountQuoteResult> ReserveAsync(
        string? rawCode,
        Order order,
        int? memberId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        var quote = await QuoteAsync(rawCode, order.SubtotalAmount, userId, cancellationToken);
        if (!quote.IsValid || !quote.DiscountCodeId.HasValue)
            return quote;

        order.DiscountCodeId = quote.DiscountCodeId.Value;
        order.DiscountCodeSnapshot = quote.Code;
        order.DiscountAmount = quote.DiscountAmount;
        order.TotalAmount = quote.FinalAmount;
        _db.DiscountRedemptions.Add(new DiscountRedemption
        {
            DiscountCodeId = quote.DiscountCodeId.Value,
            Order = order,
            MemberId = memberId,
            RedeemedByUserId = userId,
            CodeSnapshot = quote.Code!,
            DiscountAmount = quote.DiscountAmount,
            Status = DiscountRedemptionStatus.Reserved,
            ReservedAt = TimeHelper.NowVN()
        });
        return quote;
    }

    private static DiscountQuoteResult Valid(int? id, string? code, decimal discount, decimal finalAmount) =>
        new(true, null, id, code, discount, finalAmount);

    private static DiscountQuoteResult Invalid(string error, decimal subtotal) =>
        new(false, error, null, null, 0, subtotal);
}
