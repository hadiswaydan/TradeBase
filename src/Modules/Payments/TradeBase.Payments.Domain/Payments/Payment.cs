using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Payments.Domain.Payments;

/// <summary>
/// The payment of one order (D5): what must be paid, and every attempt at paying it. An order has
/// at most one payment, which has any number of failed attempts and at most one that succeeded
/// (spec 3.4).
/// </summary>
/// <remarks>
/// The payment doesn't decide whether the <em>order</em> can still be paid (deadline, cancelled):
/// Orders owns that rule (D3). The use case asks Orders before charging.
/// </remarks>
public sealed class Payment : AggregateRoot<PaymentId>
{
    private readonly List<PaymentAttempt> _attempts;

    private Payment(PaymentId id, OrderId orderId, CustomerId customerId, Money amount, DateTimeOffset createdAt)
        : base(id)
    {
        OrderId = orderId;
        CustomerId = customerId;
        Amount = amount;
        Status = PaymentStatus.Pending;
        CreatedAt = createdAt;
        _attempts = [];
    }

    // For EF Core only; see Product. EF fills _attempts from its table.
#pragma warning disable CS8618
    private Payment()
        : base(default!)
    {
        _attempts = [];
    }
#pragma warning restore CS8618

    /// <summary>Unique: one payment per order (D5).</summary>
    public OrderId OrderId { get; }

    /// <summary>Copied from the order, so "is this my payment?" needs no call to Orders (O8).</summary>
    public CustomerId CustomerId { get; }

    /// <summary>The order's total, fixed when the first attempt is made. Always greater than zero.</summary>
    public Money Amount { get; }

    public PaymentStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary>When the successful attempt was made. Null while pending.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<PaymentAttempt> Attempts => _attempts.AsReadOnly();

    /// <summary>Starts the payment of an order, at its first attempt.</summary>
    public static Payment Start(OrderId orderId, CustomerId customerId, Money amount, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(orderId);
        ArgumentNullException.ThrowIfNull(customerId);
        ArgumentNullException.ThrowIfNull(amount);

        // Orders never creates a free order, so a zero amount here is a bug.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount.Amount, nameof(amount));

        return new Payment(PaymentId.New(), orderId, customerId, amount, now);
    }

    /// <summary>The attempt made with this key, or null if the key is new to this payment.</summary>
    public PaymentAttempt? FindAttempt(IdempotencyKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        foreach (var attempt in _attempts)
        {
            if (attempt.IdempotencyKey == key)
            {
                return attempt;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a new attempt may be made. Call it <b>before</b> charging: once one attempt has
    /// succeeded, the order is paid and nothing more may be charged (D5).
    /// </summary>
    public Result CheckNewAttemptAllowed()
    {
        if (Status == PaymentStatus.Succeeded)
        {
            return PaymentsErrors.AlreadyPaid;
        }

        return Result.Success();
    }

    /// <summary>
    /// The provider charged the customer. The payment is complete. Raises
    /// <see cref="PaymentSucceeded"/>; it can happen only once, since a succeeded payment takes
    /// no more attempts.
    /// </summary>
    public PaymentAttempt RecordSucceededAttempt(IdempotencyKey key, DateTimeOffset now)
    {
        var attempt = Add(PaymentAttempt.Succeeded(key, now));

        Status = PaymentStatus.Succeeded;
        CompletedAt = now;
        Raise(new PaymentSucceeded(Id, OrderId, CustomerId, Amount, now));
        return attempt;
    }

    /// <summary>The provider refused. The payment stays pending, so the customer can try again (spec 1.4.5).</summary>
    public PaymentAttempt RecordFailedAttempt(IdempotencyKey key, string failureReason, DateTimeOffset now) =>
        Add(PaymentAttempt.Failed(key, failureReason, now));

    /// <summary>
    /// Both cases below are bugs, not business outcomes: the use case checked
    /// <see cref="CheckNewAttemptAllowed"/> and <see cref="FindAttempt"/> on this same instance
    /// a moment earlier (F1).
    /// </summary>
    private PaymentAttempt Add(PaymentAttempt attempt)
    {
        if (Status == PaymentStatus.Succeeded)
        {
            throw new InvalidOperationException("The payment already succeeded. Call CheckNewAttemptAllowed before charging.");
        }

        if (FindAttempt(attempt.IdempotencyKey) is not null)
        {
            throw new InvalidOperationException($"Idempotency key '{attempt.IdempotencyKey}' was already used for this payment.");
        }

        _attempts.Add(attempt);
        return attempt;
    }
}
