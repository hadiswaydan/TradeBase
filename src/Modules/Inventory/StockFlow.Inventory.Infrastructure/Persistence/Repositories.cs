using Microsoft.EntityFrameworkCore;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.Inventory.Domain.Reservations;
using StockFlow.Inventory.Domain.Transfers;
using StockFlow.Inventory.Domain.Warehouses;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Infrastructure.Persistence;

internal sealed class WarehouseRepository(InventoryDbContext db) : IWarehouseRepository
{
    public Task<Warehouse?> GetByIdAsync(WarehouseId warehouseId, CancellationToken cancellationToken) =>
        db.Warehouses.FirstOrDefaultAsync(warehouse => warehouse.Id == warehouseId, cancellationToken);

    public Task<bool> CodeExistsAsync(WarehouseCode code, CancellationToken cancellationToken) =>
        db.Warehouses.AnyAsync(warehouse => warehouse.Code == code, cancellationToken);

    public Task<bool> PriorityTakenAsync(int priority, WarehouseId? excluding, CancellationToken cancellationToken) =>
        db.Warehouses.AnyAsync(
            warehouse => warehouse.Priority == priority && (excluding == null || warehouse.Id != excluding),
            cancellationToken);

    public void Add(Warehouse warehouse) => db.Warehouses.Add(warehouse);
}

internal sealed class InventoryBalanceRepository(InventoryDbContext db) : IInventoryBalanceRepository
{
    public async Task<IReadOnlyList<InventoryBalance>> GetForProductsAsync(
        WarehouseId warehouseId,
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(productIds);
        if (productIds.Count == 0)
        {
            return [];
        }

        // Already-tracked balances come back as the same objects, so a use case that loads the
        // same balance twice (a transfer's source and destination never overlap, but be safe)
        // works on one instance.
        return await db.Balances
            .Where(balance => balance.WarehouseId == warehouseId && productIds.Contains(balance.ProductId))
            .ToListAsync(cancellationToken);
    }

    public void Add(InventoryBalance balance) => db.Balances.Add(balance);
}

internal sealed class ReservationRepository(InventoryDbContext db) : IReservationRepository
{
    // Owned items load with their reservation automatically: no Include needed.
    public Task<InventoryReservation?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken) =>
        db.Reservations.FirstOrDefaultAsync(reservation => reservation.OrderId == orderId, cancellationToken);

    public void Add(InventoryReservation reservation) => db.Reservations.Add(reservation);
}

internal sealed class StockTransferRepository(InventoryDbContext db) : IStockTransferRepository
{
    public void Add(StockTransfer transfer) => db.Transfers.Add(transfer);
}

internal sealed class MovementRepository(InventoryDbContext db) : IMovementRepository
{
    public void Add(InventoryMovement movement) => db.Movements.Add(movement);
}
