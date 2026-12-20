using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Fulfillment.Domain.Shipments;

/// <summary>The parcel left the warehouse with the carrier's tracking number.</summary>
public sealed record ShipmentShipped(
    ShipmentId ShipmentId,
    OrderId OrderId,
    CustomerId CustomerId,
    TrackingNumber TrackingNumber,
    DateTimeOffset OccurredAt) : IDomainEvent;
