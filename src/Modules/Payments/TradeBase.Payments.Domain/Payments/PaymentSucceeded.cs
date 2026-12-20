using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Payments.Domain.Payments;

/// <summary>The provider charged the customer for the order. Raised once per payment.</summary>
public sealed record PaymentSucceeded(
    PaymentId PaymentId,
    OrderId OrderId,
    CustomerId CustomerId,
    Money Amount,
    DateTimeOffset OccurredAt) : IDomainEvent;
