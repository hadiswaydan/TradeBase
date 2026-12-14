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
        var ids = productIds.Distinct().ToList();

        // Inactive warehouses are left out, so checkout never selects one (I2).
        var warehouses = await db.Warehouses
            .AsNoTracking()
            .Where(warehouse => warehouse.IsActive)
            .OrderBy(warehouse => warehouse.Priority)
            .Select(warehouse => new { warehouse.Id, warehouse.Priority })
            .ToListAsync(cancellationToken);

        var available = ids.Count == 0
            ? []
            : await db.Balances
                .AsNoTracking()
                .Where(balance => ids.Contains(balance.ProductId))
                .Select(balance => new { balance.WarehouseId, balance.ProductId, Available = balance.OnHand - balance.Reserved })
                .ToListAsync(cancellationToken);

        var byWarehouse = available.ToLookup(row => row.WarehouseId);
        return warehouses
            .Select(warehouse =>
            {
                var stocked = byWarehouse[warehouse.Id].ToDictionary(row => row.ProductId, row => row.Available);
                var perProduct = ids.ToDictionary(id => id, id => stocked.GetValueOrDefault(id));
                return new WarehouseAvailability(warehouse.Id, warehouse.Priority, perProduct);
            })
            .ToList();
    }

    public Task<bool> WarehouseExistsAsync(Guid warehouseId, CancellationToken cancellationToken) =>
        warehouseId == Guid.Empty
            ? Task.FromResult(false)
            : db.Warehouses.AnyAsync(warehouse => warehouse.Id == new WarehouseId(warehouseId), cancellationToken);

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
        var rows = await db.Balances
            .AsNoTracking()
            .Where(balance => balance.WarehouseId == id)
            .Select(balance => new { balance.ProductId, balance.OnHand, balance.Reserved })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new StockLevel(row.ProductId.Value, row.OnHand, row.Reserved, row.OnHand - row.Reserved))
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
                movement.OccurredAt))
            .ToList();
    }
}
