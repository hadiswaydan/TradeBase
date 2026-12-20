using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.Orders.Contracts.IntegrationEvents;
using StockFlow.Orders.Domain.Orders;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.Orders.Infrastructure.IntegrationEvents;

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
