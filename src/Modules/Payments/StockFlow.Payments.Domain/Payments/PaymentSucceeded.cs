using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Payments.Domain.Payments;

/// <summary>The provider charged the customer for the order. Raised once per payment.</summary>
public sealed record PaymentSucceeded(
    PaymentId PaymentId,
    OrderId OrderId,
    CustomerId CustomerId,
    Money Amount,
    DateTimeOffset OccurredAt) : IDomainEvent;
