namespace TradeBase.Payments.Domain.Payments;

// Payments' own IDs, written like the SharedKernel ones (see ProductId). Not in SharedKernel:
// no other module refers to a payment yet.

public sealed record PaymentId
{
    public PaymentId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A payment ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static PaymentId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}

public sealed record PaymentAttemptId
{
    public PaymentAttemptId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A payment attempt ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    public static PaymentAttemptId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
