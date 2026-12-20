using Microsoft.EntityFrameworkCore;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Contracts;
using StockFlow.Inventory.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Infrastructure.Queries;

/// <summary>No tracking, flat records, only the columns needed. Never used to change data.</summary>
internal sealed class InventoryReadStore(InventoryDbContext db) : IInventoryReadStore
{
    public async Task<IReadOnlyList<WarehouseAvailability>> GetAvailabilityAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(productIds);

        // Inactive warehouses are left out, so checkout never selects one (I2).
        var warehouses = await db.Warehouses
            .AsNoTracking()
            .Where(warehouse => warehouse.IsActive)
            .OrderBy(warehouse => warehouse.Priority)
            .ToListAsync(cancellationToken);

        var balances = await db.Balances
            .AsNoTracking()
            .Where(balance => productIds.Contains(balance.ProductId))
            .ToListAsync(cancellationToken);

        var result = new List<WarehouseAvailability>();
        foreach (var warehouse in warehouses)
        {
            // Every requested product starts at 0, then gets what this warehouse actually has.
            var available = new Dictionary<ProductId, int>();
            foreach (var productId in productIds)
            {
                available[productId] = 0;
            }

            foreach (var balance in balances.Where(balance => balance.WarehouseId == warehouse.Id))
            {
                available[balance.ProductId] = balance.Available;
            }

            result.Add(new WarehouseAvailability(warehouse.Id, warehouse.Priority, available));
        }

        return result;
    }

    public async Task<bool> WarehouseExistsAsync(Guid warehouseId, CancellationToken cancellationToken)
    {
        if (warehouseId == Guid.Empty)
        {
            return false;
        }

        var id = new WarehouseId(warehouseId);
        return await db.Warehouses.AnyAsync(warehouse => warehouse.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<WarehouseSummary>> ListWarehousesAsync(CancellationToken cancellationToken)
    {
        var warehouses = await db.Warehouses
            .AsNoTracking()
            .OrderBy(warehouse => warehouse.Priority)
            .ToListAsync(cancellationToken);

        return warehouses
            .Select(warehouse => new WarehouseSummary(
                warehouse.Id.Value,
                warehouse.Code.Value,
                warehouse.Name,
                warehouse.Priority,
                warehouse.IsActive))
            .ToList();
    }

    public async Task<IReadOnlyList<StockLevel>> GetWarehouseStockAsync(Guid warehouseId, CancellationToken cancellationToken)
    {
        var id = new WarehouseId(warehouseId);
        var balances = await db.Balances
            .AsNoTracking()
            .Where(balance => balance.WarehouseId == id)
            .ToListAsync(cancellationToken);

        // Sorted here, not in SQL: SQL Server orders GUIDs differently from .NET.
        return balances
            .Select(balance => new StockLevel(balance.ProductId.Value, balance.OnHand, balance.Reserved, balance.Available))
            .OrderBy(level => level.ProductId)
            .ToList();
    }

    public async Task<IReadOnlyList<MovementEntry>> GetMovementsAsync(Guid warehouseId, Guid productId, CancellationToken cancellationToken)
    {
        if (productId == Guid.Empty)
        {
            return [];
        }

        var warehouse = new WarehouseId(warehouseId);
        var product = new ProductId(productId);
        var movements = await db.Movements
            .AsNoTracking()
            .Where(movement => movement.WarehouseId == warehouse && movement.ProductId == product)
            .OrderBy(movement => movement.OccurredAt)
            .ThenBy(movement => movement.Id)
            .ToListAsync(cancellationToken);

        return movements
            .Select(movement => new MovementEntry(
                movement.Id.Value,
                movement.Type.ToString(),
                movement.QuantityChange,
                movement.Reference.Type.ToString(),
                movement.Reference.Id,
                movement.PerformedBy.Value,
                movement.OccurredAt))
            .ToList();
    }
}
