using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.Orders.Contracts.IntegrationEvents;

/// <summary>
/// A customer placed an order; it waits for payment (spec section 5). For example, Notifications
/// confirms the order by email.
/// </summary>
/// <param name="Total">The order's total, in <paramref name="Currency"/>.</param>
/// <param name="Currency">Three letters, such as EUR.</param>
public sealed record OrderPlacedIntegrationEvent(
    Guid OrderId,
    Guid CustomerId,
    decimal Total,
    string Currency,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
