using System.Globalization;

namespace StockFlow.SharedKernel.Domain;

/// <summary>
/// An amount in a currency. Never negative, at most <see cref="DecimalPlaces"/> decimal places.
/// </summary>
/// <remarks>
/// <para>
/// Zero is allowed: an order total or a discount can be zero. Whether a <em>price</em> may be
/// zero is a rule of the thing being priced, so <c>Product</c> enforces "greater than zero",
/// not <see cref="Money"/>.
/// </para>
/// <para>
/// A value with too many decimals is rejected, never rounded: a price nobody typed must not end
/// up in the database. Validators call <see cref="HasValidPrecision"/>, so the rule exists once.
/// </para>
/// <para>
/// Because this is a record, two instances with the same amount and currency are equal:
/// <c>10.00 EUR == 10.00 EUR</c>. Note that <c>10.0m</c> and <c>10.00m</c> are equal decimals.
/// </para>
/// </remarks>
public sealed record Money
{
    public const int DecimalPlaces = 2;

    public Money(decimal amount, Currency currency)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentNullException.ThrowIfNull(currency);

        if (!HasValidPrecision(amount))
        {
            throw new ArgumentException($"An amount can have at most {DecimalPlaces} decimal places.", nameof(amount));
        }

        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public static bool HasValidPrecision(decimal amount) => decimal.Round(amount, DecimalPlaces) == amount;

    public override string ToString() => $"{Amount.ToString("0.00", CultureInfo.InvariantCulture)} {Currency}";
}
