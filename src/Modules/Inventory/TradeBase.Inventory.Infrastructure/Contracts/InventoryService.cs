using TradeBase.Inventory.Application.Abstractions;
using TradeBase.Inventory.Application.Reservations;
using TradeBase.Inventory.Contracts;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Inventory.Infrastructure.Contracts;

/// <summary>
/// Inventory's answer to other modules. A thin adapter: the rules live in the application
/// handlers, this only translates the contract's calls into them. All of it runs in the caller's
/// scope, so the staged changes are saved by the caller's commit.
/// </summary>
internal sealed class InventoryService(
    IInventoryReadStore readStore,
    ReserveStockHandler reserve,
    ReleaseReservationHandler release,
    ConsumeReservationHandler consume) : IInventoryService
{
    public Task<IReadOnlyList<WarehouseAvailability>> GetAvailabilityAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken) =>
        readStore.GetAvailabilityAsync(productIds, cancellationToken);

    public Task<Result> ReserveStockAsync(
        OrderId orderId,
        WarehouseId warehouseId,
        IReadOnlyCollection<StockLine> lines,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return reserve.HandleAsync(new ReserveStockCommand(orderId, warehouseId, lines.ToList(), expiresAt), cancellationToken);
    }

    public Task<Result> ReleaseReservationAsync(OrderId orderId, StockReleaseReason reason, CancellationToken cancellationToken) =>
        release.HandleAsync(orderId, reason, cancellationToken);

    public Task<Result> ConsumeReservationAsync(OrderId orderId, UserId shippedBy, CancellationToken cancellationToken) =>
        consume.HandleAsync(orderId, shippedBy, cancellationToken);
}
