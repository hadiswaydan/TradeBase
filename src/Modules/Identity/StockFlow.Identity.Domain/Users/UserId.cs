namespace StockFlow.Identity.Domain.Users;

/// <summary>
/// Identifies a login (one person). Only Identity uses it today, so it lives here rather than in
/// SharedKernel (D7). When another module needs to record <em>who</em> did something (Orders'
/// history, O7; Inventory's PerformedBy, I4), it moves to SharedKernel.
/// </summary>
/// <remarks>
/// A login and a customer account are different things: a <see cref="Customers.CustomerAccount"/>
/// is a business, a user is a person who signs in for it (ID2).
/// </remarks>
public sealed record UserId
{
    public UserId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A user ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static UserId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
