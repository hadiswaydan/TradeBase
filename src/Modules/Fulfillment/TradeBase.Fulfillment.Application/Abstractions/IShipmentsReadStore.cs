namespace TradeBase.Fulfillment.Application.Abstractions;

/// <summary>Shipments as screens show them. No tracking; never used to change data.</summary>
public interface IShipmentsReadStore
{
    Task<ShipmentDetails?> GetAsync(Guid shipmentId, CancellationToken cancellationToken);

    Task<ShipmentDetails?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Oldest first, at most <paramref name="max"/>. Each filter is skipped when null.</summary>
    Task<IReadOnlyList<ShipmentDetails>> ListAsync(
        string? status,
        Guid? warehouseId,
        int max,
        CancellationToken cancellationToken);
}

public sealed record ShipmentDetails(
    Guid ShipmentId,
    Guid OrderId,
    Guid CustomerId,
    Guid WarehouseId,
    string Status,
    string? TrackingNumber,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ShippedAt,
    DateTimeOffset? DeliveredAt,
    IReadOnlyList<ShipmentItemDetails> Items);

public sealed record ShipmentItemDetails(Guid OrderItemId, Guid ProductId, int Quantity);
