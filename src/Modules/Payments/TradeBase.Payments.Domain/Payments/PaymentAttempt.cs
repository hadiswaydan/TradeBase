using TradeBase.SharedKernel.Domain;

namespace TradeBase.Payments.Domain.Payments;

/// <summary>
/// One try at paying, with its answer. Never changes after it is recorded: a new try is a new
/// attempt with a new idempotency key.
/// </summary>
public sealed class PaymentAttempt : Entity<PaymentAttemptId>
{
    public const int FailureReasonMaxLength = 500;

    private PaymentAttempt(
        PaymentAttemptId id,
        IdempotencyKey idempotencyKey,
        PaymentAttemptStatus status,
        string? failureReason,
        DateTimeOffset createdAt)
        : base(id)
    {
        IdempotencyKey = idempotencyKey;
        Status = status;
        FailureReason = failureReason;
        CreatedAt = createdAt;
    }

    // For EF Core only; see Product.
#pragma warning disable CS8618
    private PaymentAttempt()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public IdempotencyKey IdempotencyKey { get; }

    public PaymentAttemptStatus Status { get; }

    /// <summary>Why the provider refused, in words the customer may see. Null when it succeeded.</summary>
    public string? FailureReason { get; }

    public DateTimeOffset CreatedAt { get; }

    internal static PaymentAttempt Succeeded(IdempotencyKey key, DateTimeOffset now) =>
        new(PaymentAttemptId.New(), key, PaymentAttemptStatus.Succeeded, null, now);

    internal static PaymentAttempt Failed(IdempotencyKey key, string failureReason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failureReason);

        var trimmed = failureReason.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, FailureReasonMaxLength, nameof(failureReason));

        return new PaymentAttempt(PaymentAttemptId.New(), key, PaymentAttemptStatus.Failed, trimmed, now);
    }
}
