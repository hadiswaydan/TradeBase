using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Orders.Domain.Quotes;

/// <summary>
/// One product in a quote: what the customer asked for, what the chosen warehouse can offer,
/// and the price at the time of the quote. Part of <see cref="CheckoutQuote"/>, never shared.
/// </summary>
/// <remarks>
/// Lines offered 0 are kept, so the customer sees what is missing (spec 1.3: "Monitor 3 → 0").
/// They are left out of the order (spec 1.3.7).
/// </remarks>
public sealed class QuoteLine
{
    internal QuoteLine(ProductId productId, string sku, string productName, Money unitPrice, int requested, int offered)
    {
        ArgumentNullException.ThrowIfNull(productId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentException.ThrowIfNullOrWhiteSpace(productName);
        ArgumentNullException.ThrowIfNull(unitPrice);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(requested);
        ArgumentOutOfRangeException.ThrowIfNegative(offered);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offered, requested);

        ProductId = productId;
        Sku = sku;
        ProductName = productName;
        UnitPrice = unitPrice;
        Requested = requested;
        Offered = offered;
    }

    // For EF Core only; see Product.
#pragma warning disable CS8618
    private QuoteLine()
    {
    }
#pragma warning restore CS8618

    public ProductId ProductId { get; }

    /// <summary>Snapshot from Catalog when the quote was made.</summary>
    public string Sku { get; }

    /// <summary>Snapshot from Catalog when the quote was made.</summary>
    public string ProductName { get; }

    /// <summary>Snapshot from Catalog when the quote was made. Accepting checks it is still current (O2).</summary>
    public Money UnitPrice { get; }

    public int Requested { get; }

    /// <summary>Between 0 and <see cref="Requested"/>.</summary>
    public int Offered { get; }

    public Money OfferedTotal => new(UnitPrice.Amount * Offered, UnitPrice.Currency);
}
