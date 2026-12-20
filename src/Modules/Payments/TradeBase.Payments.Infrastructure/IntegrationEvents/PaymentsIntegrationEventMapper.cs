using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Payments.Contracts.IntegrationEvents;
using TradeBase.Payments.Domain.Payments;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.IntegrationEvents;

namespace TradeBase.Payments.Infrastructure.IntegrationEvents;

/// <summary>Which of Payments' domain events other modules hear about (F4, OB2).</summary>
internal sealed class PaymentsIntegrationEventMapper : IIntegrationEventMapper
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent)
    {
        if (domainEvent is PaymentSucceeded succeeded)
        {
            return new PaymentSucceededIntegrationEvent(
                succeeded.PaymentId.Value,
                succeeded.OrderId.Value,
                succeeded.CustomerId.Value,
                succeeded.Amount.Amount,
                succeeded.Amount.Currency.Code,
                succeeded.OccurredAt);
        }

        return null;
    }
}
