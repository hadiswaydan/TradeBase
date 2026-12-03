using System.Globalization;

namespace StockFlow.Inventory.Domain.Common;

/// <summary>
/// A requested change in stock: a whole number of units, always greater than zero (I1).
/// </summary>
/// <remarks>
/// Stock levels (<c>OnHand</c>, <c>Reserved</c>) are plain integers because zero is a valid level.
/// Zero is never a valid <em>change</em>, so every operation that changes stock takes a
/// <see cref="Quantity"/>, and the balance never has to check for zero or negative input.
/// A value of zero or less reaching this type means request validation missed it: a bug, so it
/// throws (F1).
/// </remarks>
public sealed record Quantity
{
    public Quantity(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        Value = value;
    }

    public int Value { get; }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
