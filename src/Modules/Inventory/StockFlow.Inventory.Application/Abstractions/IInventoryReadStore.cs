using StockFlow.Inventory.Contracts;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Application.Abstractions;

/// <summary>Read-only queries. Like Catalog's read store: no aggregates, no tracking, flat records.</summary>
public interface IInventoryReadStore
{
    /// <summary>Backs the contract's GetAvailability: active warehouses only, ordered by priority.</summary>
    Task<IReadOnlyList<WarehouseAvailability>> GetAvailabilityAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken);

    Task<bool> WarehouseExistsAsync(Guid warehouseId, CancellationToken cancellationToken);

    Task<IReadOnlyList<WarehouseSummary>> ListWarehousesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StockLevel>> GetWarehouseStockAsync(Guid warehouseId, CancellationToken cancellationToken);

    /// <summary>The audit trail of one balance, oldest first.</summary>
    Task<IReadOnlyList<MovementEntry>> GetMovementsAsync(Guid warehouseId, Guid productId, CancellationToken cancellationToken);
}

public sealed record WarehouseSummary(Guid Id, string Code, string Name, int Priority, bool IsActive);

public sealed record StockLevel(Guid ProductId, int OnHand, int Reserved, int Available);

public sealed record MovementEntry(
    Guid Id,
    string Type,
    int QuantityChange,
    string ReferenceType,
    Guid ReferenceId,
    Guid PerformedBy,
    DateTimeOffset OccurredAt);
