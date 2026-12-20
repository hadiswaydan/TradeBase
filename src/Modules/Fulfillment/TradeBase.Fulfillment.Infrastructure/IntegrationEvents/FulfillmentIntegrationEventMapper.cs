using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Fulfillment.Contracts.IntegrationEvents;
using TradeBase.Fulfillment.Domain.Shipments;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.IntegrationEvents;

namespace TradeBase.Fulfillment.Infrastructure.IntegrationEvents;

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
