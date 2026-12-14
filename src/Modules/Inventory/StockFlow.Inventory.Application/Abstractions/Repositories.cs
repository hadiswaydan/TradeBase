using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.Inventory.Domain.Reservations;
using StockFlow.Inventory.Domain.Transfers;
using StockFlow.Inventory.Domain.Warehouses;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Application.Abstractions;

/// <summary>
/// Loads and stages Inventory aggregates for changes. Same rules as Catalog's repositories:
/// <c>Add</c> only stages, loaded aggregates are tracked, nothing is saved until
/// <c>IUnitOfWork.CommitAsync</c>, and nothing is ever deleted.
/// </summary>
public interface IWarehouseRepository
{
    Task<Warehouse?> GetByIdAsync(WarehouseId warehouseId, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(WarehouseCode code, CancellationToken cancellationToken);

    /// <summary>Pass <paramref name="excluding"/> when changing an existing warehouse's priority.</summary>
    Task<bool> PriorityTakenAsync(int priority, WarehouseId? excluding, CancellationToken cancellationToken);

    void Add(Warehouse warehouse);
}

public interface IInventoryBalanceRepository
{
    /// <summary>
    /// The balances that exist for these products in one warehouse. A product the warehouse has
    /// never stocked has no balance and is simply missing from the result.
    /// </summary>
    Task<IReadOnlyList<InventoryBalance>> GetForProductsAsync(
        WarehouseId warehouseId,
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken);

    void Add(InventoryBalance balance);
}

public interface IReservationRepository
{
    Task<InventoryReservation?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken);

    void Add(InventoryReservation reservation);
}

/// <summary>Write-only: transfers and movements are immutable records, never loaded to be changed.</summary>
public interface IStockTransferRepository
{
    void Add(StockTransfer transfer);
}

public interface IMovementRepository
{
    void Add(InventoryMovement movement);
}
