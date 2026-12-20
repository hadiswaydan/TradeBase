using TradeBase.SharedKernel.IntegrationEvents;

namespace TradeBase.Fulfillment.Contracts.IntegrationEvents;

/// <summary>
/// The order's parcel left the warehouse, and the order is Shipped in the same commit. For
/// example, Notifications sends the customer the tracking number.
/// </summary>
public sealed record ShipmentShippedIntegrationEvent(
    Guid ShipmentId,
    Guid OrderId,
    Guid CustomerId,
    string TrackingNumber,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
