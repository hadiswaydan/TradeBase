namespace TradeBase.Payments.Application.Abstractions;

/// <summary>The read side, as in the other modules: no aggregates, flat records.</summary>
public interface IPaymentsReadStore
{
    /// <summary>The payment of this order with all its attempts, or null if nobody has tried to pay yet.</summary>
    Task<PaymentDetails?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken);
}

public sealed record PaymentDetails(
    Guid PaymentId,
    Guid OrderId,
    Guid CustomerId,
    string Status,
    decimal Amount,
    string Currency,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<PaymentAttemptDetails> Attempts);

public sealed record PaymentAttemptDetails(Guid AttemptId, string Status, string? FailureReason, DateTimeOffset CreatedAt);
