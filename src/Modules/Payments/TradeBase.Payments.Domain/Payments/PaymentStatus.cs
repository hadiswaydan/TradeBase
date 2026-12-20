namespace TradeBase.Payments.Domain.Payments;

/// <summary>
/// Where the payment of one order stands. It never goes back: once an attempt succeeded, the
/// order is paid.
/// </summary>
public enum PaymentStatus
{
    /// <summary>Not paid yet. Failed attempts may exist; the customer can try again (spec 1.4.5).</summary>
    Pending,

    /// <summary>One attempt succeeded. No further attempts are accepted (D5).</summary>
    Succeeded,
}

/// <summary>
/// The outcome of one attempt. There is no "pending" attempt: the simulated provider answers
/// straight away, and an attempt is saved only together with its answer (P3).
/// </summary>
public enum PaymentAttemptStatus
{
    Succeeded,
    Failed,
}
