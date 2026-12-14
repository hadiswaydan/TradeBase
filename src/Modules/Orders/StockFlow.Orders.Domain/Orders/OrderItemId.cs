namespace StockFlow.Orders.Domain.Orders;

/// <summary>
/// Identifies one line of an order. Fulfillment's shipment items will point to it (spec 3.5),
/// which is why order items have an ID while quote lines don't.
/// </summary>
public sealed record OrderItemId
{
    public OrderItemId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An order item ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    public static OrderItemId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
