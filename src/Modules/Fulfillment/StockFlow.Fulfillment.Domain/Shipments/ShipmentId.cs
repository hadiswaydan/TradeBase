namespace StockFlow.Fulfillment.Domain.Shipments;

/// <summary>Identifies a shipment. Fulfillment's own ID; written like the SharedKernel ones (see ProductId).</summary>
public sealed record ShipmentId
{
    public ShipmentId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A shipment ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static ShipmentId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
