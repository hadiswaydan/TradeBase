using TradeBase.SharedKernel.Ids;

namespace TradeBase.Fulfillment.Domain.Shipments;

/// <summary>
/// One line to pick: which order item, which product, how many (spec 3.5). The quantity is the
/// order's accepted quantity; there are no partial shipments (spec 1.6.3).
/// </summary>
/// <param name="OrderItemId">The order item it fulfills. Unique within a shipment.</param>
/// <param name="ProductId">Copied from the order, so a picking list needs no call to Orders (FU3).</param>
public sealed record ShipmentItem(Guid OrderItemId, ProductId ProductId, int Quantity);
