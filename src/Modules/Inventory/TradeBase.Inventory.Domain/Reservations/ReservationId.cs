namespace TradeBase.Inventory.Domain.Reservations;

/// <summary>
/// Identifies an inventory reservation. Used only inside Inventory.
/// </summary>
/// <remarks>See <see cref="TradeBase.SharedKernel.Ids.ProductId"/> for why IDs are written this way.</remarks>
public sealed record ReservationId
{
    public ReservationId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A reservation ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static ReservationId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
