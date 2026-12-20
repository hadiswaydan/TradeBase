using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Fulfillment.Domain.Shipments;

/// <summary>The parcel left the warehouse with the carrier's tracking number.</summary>
public sealed record ShipmentShipped(
    ShipmentId ShipmentId,
    OrderId OrderId,
    CustomerId CustomerId,
    TrackingNumber TrackingNumber,
    DateTimeOffset OccurredAt) : IDomainEvent;
