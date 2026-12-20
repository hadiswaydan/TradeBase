namespace StockFlow.SharedKernel.Ids;

/// <summary>
/// Identifies a login: one person, a customer's user or an employee. Owned by Identity, which
/// creates it; other modules record it as "who did this" (Orders' history, O7; Inventory's
/// movements and transfers). It started in Identity and moved here when they needed it (D7).
/// </summary>
/// <remarks>
/// A login and a customer account are different things: a customer account is a business, a
/// user is a person who signs in for it (ID2). See <see cref="ProductId"/> for why IDs are
/// written this way.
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

    /// <summary>Creates a new time-ordered ID (F2). Only Identity creates users.</summary>
    public static UserId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
