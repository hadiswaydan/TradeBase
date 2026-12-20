using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Inventory.Contracts;

/// <summary>
/// What other modules may ask Inventory (Inventory design, section 6). They never see a balance,
/// a reservation or a warehouse entity: only these operations and records.
/// </summary>
/// <remarks>
/// <para>
/// <b>Keyed by order.</b> One reservation per order, so callers never handle reservation IDs.
/// </para>
/// <para>
/// <b>Nothing here commits.</b> The three write operations stage their changes in the caller's
/// scope. The calling use case commits once, together with its own changes, through
/// <c>IUnitOfWork</c> (F5). Checkout's "create order + reserve stock" is therefore atomic.
/// </para>
/// <para>
/// <b>Business outcomes are results</b>, not exceptions (F1): "not enough stock" is a normal answer.
/// </para>
/// </remarks>
public interface IInventoryService
{
    /// <summary>
    /// Available quantity of each requested product in every <em>active</em> warehouse, ordered by
    /// warehouse priority. A product a warehouse doesn't stock is reported as 0. Orders uses this
    /// for checkout quotes and warehouse selection.
    /// </summary>
    Task<IReadOnlyList<WarehouseAvailability>> GetAvailabilityAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Reserves exactly the given quantities in one warehouse, or nothing at all. On
    /// insufficient stock the error lists every short line; call
    /// <see cref="GetAvailabilityAsync"/> for current numbers to build a refreshed quote.
    /// </summary>
    Task<Result> ReserveStockAsync(
        OrderId orderId,
        WarehouseId warehouseId,
        IReadOnlyCollection<StockLine> lines,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken);

    /// <summary>Gives the order's reserved stock back. Succeeds if already released (idempotent).</summary>
    Task<Result> ReleaseReservationAsync(OrderId orderId, StockReleaseReason reason, CancellationToken cancellationToken);

    /// <summary>Ships the order's reserved stock: reduces on-hand stock and records shipment movements.</summary>
    /// <param name="shippedBy">The employee who shipped the parcel, recorded on each movement.</param>
    Task<Result> ConsumeReservationAsync(OrderId orderId, UserId shippedBy, CancellationToken cancellationToken);
}

/// <summary>One requested product and quantity. Quantity must be greater than zero.</summary>
public sealed record StockLine(ProductId ProductId, int Quantity);

/// <summary>What one active warehouse can offer for the requested products.</summary>
/// <param name="Priority">Lower is preferred; the last tie-breaker in warehouse selection.</param>
/// <param name="Available">Available quantity per requested product, 0 if not stocked.</param>
public sealed record WarehouseAvailability(
    WarehouseId WarehouseId,
    int Priority,
    IReadOnlyDictionary<ProductId, int> Available);

/// <summary>Why the order no longer needs its stock. Orders decides; Inventory records it (D3).</summary>
public enum StockReleaseReason
{
    Cancelled,
    Expired,
}

/// <summary>
/// Error codes the contract's operations can return that callers are expected to react to.
/// Part of the public contract, so other modules compare against these instead of copying
/// strings, and never reference Inventory's internals to find them.
/// </summary>
public static class InventoryErrorCodes
{
    /// <summary>ReserveStock: at least one line can't be met. Orders responds with a refreshed quote.</summary>
    public const string InsufficientStock = "Inventory.InsufficientStock";

    /// <summary>ReserveStock: the warehouse was deactivated after the quote was made (I2).</summary>
    public const string WarehouseInactive = "Inventory.WarehouseInactive";
}
