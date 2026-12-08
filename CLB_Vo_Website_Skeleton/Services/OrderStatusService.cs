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
    StockConflict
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
        await using var transaction = await db.Database.BeginTransactionAsync();

        var query = db.Orders.Where(order => order.Id == orderId);
        if (createdByUserId != null)
            query = query.Where(order => order.CreatedByUserId == createdByUserId);

        PackagePayment? linkedPayment = null;
        if (syncPackagePayment && status is OrderStatus.Paid or OrderStatus.Completed)
        {
            linkedPayment = await db.PackagePayments
                .FirstOrDefaultAsync(payment => payment.LinkedOrderId == orderId);
            if (linkedPayment?.Status == PackagePaymentStatus.Rejected)
                return OrderStatusUpdateResult.InvalidTransition;
        }

        var eligibleOrders = query.Where(order => order.Status != OrderStatus.Cancelled);
        if (requiredCurrentStatus.HasValue)
            eligibleOrders = eligibleOrders.Where(order => order.Status == requiredCurrentStatus.Value);

        var affected = await eligibleOrders.ExecuteUpdateAsync(
            setters => setters.SetProperty(order => order.Status, status));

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
                product.Stock = checked(product.Stock + checked((int)quantities[product.Id]));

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

        if (linkedPayment != null && linkedPayment.Status != PackagePaymentStatus.Confirmed)
        {
            linkedPayment.Status = PackagePaymentStatus.Confirmed;
            linkedPayment.ReviewedAt = TimeHelper.NowVN();
            await db.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        return OrderStatusUpdateResult.Updated;
    }
}
