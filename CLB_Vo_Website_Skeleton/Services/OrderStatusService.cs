using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public enum OrderStatusUpdateResult
{
    Updated,
    NotFound,
    AlreadyCancelled,
    InvalidTransition,
    StockConflict,
    PackageNotStandardized
}

public static class OrderStatusService
{
    public static async Task<OrderStatusUpdateResult> UpdateStatusAsync(
        AppDbContext db,
        int orderId,
        OrderStatus status,
        string? createdByUserId = null,
        OrderStatus? requiredCurrentStatus = null,
        bool syncPackagePayment = false)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        var query = db.Orders.Where(order => order.Id == orderId);
        if (createdByUserId != null)
            query = query.Where(order => order.CreatedByUserId == createdByUserId);

        PackagePayment? linkedPayment = null;
        if (syncPackagePayment && status is OrderStatus.Paid or OrderStatus.Completed)
        {
            linkedPayment = await db.PackagePayments
                .FirstOrDefaultAsync(payment => payment.LinkedOrderId == orderId);
            // Payment đã bị từ chối/hoàn tiền/khiếu nại hoàn thì đơn KHÔNG được sang
            // Paid/Completed (tránh hồi sinh thành Confirmed + cấp gói mới ngoài ý muốn).
            if (linkedPayment?.Status is PackagePaymentStatus.Rejected
                    or PackagePaymentStatus.RefundRequested
                    or PackagePaymentStatus.Refunded)
                return OrderStatusUpdateResult.InvalidTransition;
        }

        if (status is OrderStatus.Paid or OrderStatus.Completed)
        {
            var redemption = await db.DiscountRedemptions.FirstOrDefaultAsync(item => item.OrderId == orderId);
            if (redemption != null
                && (redemption.Status == DiscountRedemptionStatus.Released
                    || (redemption.Status == DiscountRedemptionStatus.Reserved
                        && redemption.ReservedAt < TimeHelper.NowVN().AddHours(-24))))
                return OrderStatusUpdateResult.InvalidTransition;
        }

        var eligibleOrders = query.Where(order => order.Status != OrderStatus.Cancelled);
        if (status == OrderStatus.Cancelled)
            eligibleOrders = eligibleOrders.Where(order => order.Status == OrderStatus.Pending);
        if (requiredCurrentStatus.HasValue)
            eligibleOrders = eligibleOrders.Where(order => order.Status == requiredCurrentStatus.Value);

        var markAsPaid = status == OrderStatus.Paid || status == OrderStatus.Completed;
        var paidAt = TimeHelper.NowVN();
        var affected = await eligibleOrders.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(order => order.Status, status)
                .SetProperty(order => order.PaidAt,
                    order => markAsPaid ? order.PaidAt ?? paidAt : order.PaidAt));

        if (affected == 0)
        {
            var existingStatus = await query.Select(order => (OrderStatus?)order.Status).FirstOrDefaultAsync();
            if (existingStatus == null)
                return OrderStatusUpdateResult.NotFound;

            return existingStatus == OrderStatus.Cancelled
                ? OrderStatusUpdateResult.AlreadyCancelled
                : OrderStatusUpdateResult.InvalidTransition;
        }

        if (status == OrderStatus.Cancelled)
        {
            var quantitiesByProduct = await db.OrderItems
                .Where(item => item.OrderId == orderId && item.ProductId.HasValue)
                .GroupBy(item => item.ProductId!.Value)
                .Select(group => new { ProductId = group.Key, Quantity = group.Sum(item => (long)item.Quantity) })
                .ToListAsync();

            var productIds = quantitiesByProduct.Select(item => item.ProductId).ToArray();
            var products = await db.Products.IgnoreQueryFilters()
                .Where(product => productIds.Contains(product.Id))
                .ToListAsync();
            var quantities = quantitiesByProduct.ToDictionary(item => item.ProductId, item => item.Quantity);

            foreach (var product in products)
            {
                var before = product.Stock;
                product.Stock = checked(product.Stock + checked((int)quantities[product.Id]));
                db.InventoryMovements.Add(new InventoryMovement
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Type = InventoryMovementType.Inbound,
                    QuantityDelta = product.Stock - before,
                    QuantityBefore = before,
                    QuantityAfter = product.Stock,
                    Reason = $"Hoàn kho do hủy đơn #{orderId}.",
                    ReferenceKey = $"order:{orderId}:cancel:product:{product.Id}",
                    CreatedByUserId = createdByUserId,
                    CreatedByName = createdByUserId ?? "Hệ thống",
                    CreatedAt = TimeHelper.NowVN()
                });
            }

            var discountRedemption = await db.DiscountRedemptions
                .FirstOrDefaultAsync(redemption => redemption.OrderId == orderId);
            if (discountRedemption != null && !discountRedemption.ReversedAt.HasValue)
            {
                discountRedemption.ReversedAt = TimeHelper.NowVN();
                discountRedemption.Status = DiscountRedemptionStatus.Released;
            }

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                return OrderStatusUpdateResult.StockConflict;
            }
        }

        if (status is OrderStatus.Paid or OrderStatus.Completed)
        {
            var discountRedemption = await db.DiscountRedemptions
                .FirstOrDefaultAsync(redemption => redemption.OrderId == orderId);
            if (discountRedemption?.Status == DiscountRedemptionStatus.Reserved
                && !discountRedemption.ReversedAt.HasValue)
            {
                discountRedemption.Status = DiscountRedemptionStatus.Redeemed;
                discountRedemption.RedeemedAt = TimeHelper.NowVN();
                await db.SaveChangesAsync();
            }
        }

        if (linkedPayment != null)
        {
            if (linkedPayment.Status != PackagePaymentStatus.Confirmed)
            {
                linkedPayment.Status = PackagePaymentStatus.Confirmed;
                linkedPayment.ReviewedAt = TimeHelper.NowVN();
            }
            // AUD-01 (đường thứ hai): đơn -> Paid/Completed đồng bộ thanh toán liên kết
            // thì phải kích hoạt luôn gói tập trong CÙNG transaction, không chỉ đổi
            // trạng thái payment. ActivateForPaymentAsync yêu cầu payment đã Confirmed
            // nên phải đặt Confirmed trước khi gọi — kể cả khi payment đã Confirmed sẵn
            // từ trước (dữ liệu legacy thiếu gói trước đợt master fix): lệnh gọi lặp vẫn
            // an toàn nhờ idempotent theo SourcePaymentId, không tạo gói thứ hai.
            // Payment phụ kiện (thiếu Member/Package) thì bỏ qua như hàng thường.
            if (linkedPayment.MemberId != null && linkedPayment.PackageId != null)
            {
                try
                {
                    await new SubscriptionActivationService(db)
                        .ActivateForPaymentAsync(linkedPayment);
                }
                catch (InvalidOperationException)
                {
                    // Gói chưa chuẩn hoá số buổi: hoàn toàn bộ thao tác (đơn không
                    // sang Paid, payment không Confirmed) để Admin bổ sung số buổi
                    // ở trang quản lý gói rồi thử lại — không tạo quyền lợi đoán.
                    await transaction.RollbackAsync();
                    return OrderStatusUpdateResult.PackageNotStandardized;
                }
            }
            await db.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        return OrderStatusUpdateResult.Updated;
    }
}
