using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public sealed class InventoryLedgerService
{
    private readonly AppDbContext _db;

    public InventoryLedgerService(AppDbContext db) => _db = db;

    public InventoryMovement CreateMovement(
        Product product,
        InventoryMovementType type,
        int before,
        int after,
        string reason,
        string? referenceKey,
        string? userId,
        string? userName,
        decimal? unitCost = null) => new()
    {
        ProductId = product.Id,
        ProductName = product.Name,
        Type = type,
        QuantityBefore = before,
        QuantityAfter = after,
        QuantityDelta = checked(after - before),
        UnitCost = unitCost,
        Reason = reason,
        ReferenceKey = referenceKey,
        CreatedByUserId = userId,
        CreatedByName = userName,
        CreatedAt = TimeHelper.NowVN()
    };

    public async Task<(bool Succeeded, string? Error)> AdjustAsync(
        int productId,
        InventoryMovementType type,
        int delta,
        decimal? unitCost,
        string? supplierName,
        string reason,
        string? userId,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        if (type is not (InventoryMovementType.Inbound or InventoryMovementType.Outbound or InventoryMovementType.Adjustment))
            return (false, "Loại giao dịch kho không hợp lệ.");
        if (delta == 0) return (false, "Số lượng thay đổi không được bằng 0.");
        if ((type == InventoryMovementType.Inbound && delta < 0)
            || (type == InventoryMovementType.Outbound && delta > 0))
            return (false, "Dấu số lượng không phù hợp với loại giao dịch.");
        if (string.IsNullOrWhiteSpace(reason)) return (false, "Vui lòng nhập lý do điều chỉnh.");

        await using var transaction = await _db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == productId, cancellationToken);
        if (product == null) return (false, "Không tìm thấy sản phẩm.");

        var before = product.Stock;
        int after;
        try
        {
            after = checked(before + delta);
        }
        catch (OverflowException)
        {
            return (false, "Số lượng vượt giới hạn cho phép.");
        }
        if (after < 0) return (false, "Không thể xuất kho vượt số lượng tồn.");

        product.Stock = after;
        var movement = CreateMovement(
            product,
            type,
            before,
            after,
            reason.Trim(),
            $"adjust:{Guid.NewGuid():N}",
            userId,
            userName,
            unitCost);
        movement.SupplierName = string.IsNullOrWhiteSpace(supplierName) ? null : supplierName.Trim();
        _db.InventoryMovements.Add(movement);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (true, null);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return (false, "Tồn kho vừa được cập nhật bởi thao tác khác. Hãy tải lại và thử lại.");
        }
    }
}
