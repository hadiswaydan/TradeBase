using TradeBase.SharedKernel.IntegrationEvents;

namespace TradeBase.Payments.Contracts.IntegrationEvents;

/// <summary>
/// The customer paid for the order, and the order is confirmed in the same commit. For example,
/// Notifications sends the "payment received" email.
/// </summary>
/// <param name="Currency">Three letters, such as EUR.</param>
public sealed record PaymentSucceededIntegrationEvent(
    Guid PaymentId,
    Guid OrderId,
    Guid CustomerId,
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
