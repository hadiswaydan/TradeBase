using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Orders.Contracts.IntegrationEvents;
using TradeBase.Orders.Domain.Orders;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.IntegrationEvents;

namespace TradeBase.Orders.Infrastructure.IntegrationEvents;

/// <summary>Which of Orders' domain events other modules hear about (F4, OB2).</summary>
internal sealed class OrdersIntegrationEventMapper : IIntegrationEventMapper
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent)
    {
        if (domainEvent is OrderPlaced placed)
        {
            return new OrderPlacedIntegrationEvent(
                placed.OrderId.Value,
                placed.CustomerId.Value,
                placed.Total.Amount,
                placed.Total.Currency.Code,
                placed.OccurredAt);
        }

        return null;
    }
}
