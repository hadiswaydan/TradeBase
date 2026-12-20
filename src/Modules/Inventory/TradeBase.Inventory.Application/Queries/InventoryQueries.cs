using TradeBase.Inventory.Application.Abstractions;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Inventory.Application.Queries;

// Read use cases, as in Catalog: no aggregates, no unit of work, flat records from the read store.
// (GetAvailability has no handler here: only other modules ask it, through IInventoryService.)

public sealed class ListWarehousesHandler(IInventoryReadStore readStore)
{
    public Task<IReadOnlyList<WarehouseSummary>> HandleAsync(CancellationToken cancellationToken) =>
        readStore.ListWarehousesAsync(cancellationToken);
}

/// <summary>OnHand, Reserved and Available for every product the warehouse has a balance for.</summary>
public sealed class GetWarehouseStockHandler(IInventoryReadStore readStore)
{
    public async Task<Result<IReadOnlyList<StockLevel>>> HandleAsync(Guid warehouseId, CancellationToken cancellationToken)
    {
        if (!await readStore.WarehouseExistsAsync(warehouseId, cancellationToken))
        {
            return InventoryApplicationErrors.WarehouseNotFound(warehouseId);
        }

        var stock = await readStore.GetWarehouseStockAsync(warehouseId, cancellationToken);

        // Explicit Success: C# has no implicit conversion from an interface type like IReadOnlyList.
        return Result<IReadOnlyList<StockLevel>>.Success(stock);
    }
}

/// <summary>The audit trail of one product in one warehouse, oldest first.</summary>
public sealed class GetMovementsHandler(IInventoryReadStore readStore)
{
    public async Task<Result<IReadOnlyList<MovementEntry>>> HandleAsync(
        Guid warehouseId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        if (!await readStore.WarehouseExistsAsync(warehouseId, cancellationToken))
        {
            return InventoryApplicationErrors.WarehouseNotFound(warehouseId);
        }

        var movements = await readStore.GetMovementsAsync(warehouseId, productId, cancellationToken);
        return Result<IReadOnlyList<MovementEntry>>.Success(movements);
    }
}
