using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.Fulfillment.Contracts.IntegrationEvents;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.Fulfillment.Infrastructure.IntegrationEvents;

/// <summary>Which of Fulfillment's domain events other modules hear about (F4, OB2).</summary>
internal sealed class FulfillmentIntegrationEventMapper : IIntegrationEventMapper
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent)
    {
        if (domainEvent is ShipmentShipped shipped)
        {
            return new ShipmentShippedIntegrationEvent(
                shipped.ShipmentId.Value,
                shipped.OrderId.Value,
                shipped.CustomerId.Value,
                shipped.TrackingNumber.Value,
                shipped.OccurredAt);
        }

        return null;
    }
}
