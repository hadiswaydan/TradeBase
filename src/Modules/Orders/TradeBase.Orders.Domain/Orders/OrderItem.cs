using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Orders.Domain.Orders;

/// <summary>
/// One accepted product line. Everything here is a snapshot taken at checkout, so later
/// changes in Catalog never touch a placed order (spec 1.1.5). Never changes after creation.
/// </summary>
public sealed class OrderItem : Entity<OrderItemId>
{
    internal OrderItem(OrderItemId id, ProductId productId, string sku, string productName, Money unitPrice, int quantity)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(productId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentException.ThrowIfNullOrWhiteSpace(productName);
        ArgumentNullException.ThrowIfNull(unitPrice);
        ArgumentOutOfRangeException.ThrowIfZero(unitPrice.Amount, nameof(unitPrice));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        ProductId = productId;
        Sku = sku;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    // For EF Core only; see Product.
#pragma warning disable CS8618
    private OrderItem()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public ProductId ProductId { get; }

    public string Sku { get; }

    /// <summary>The spec's <c>ProductNameSnapshot</c>.</summary>
    public string ProductName { get; }

    public Money UnitPrice { get; }

    /// <summary>The quantity actually accepted (spec 1.3.10), not the one first requested.</summary>
    public int Quantity { get; }

    /// <summary>Calculated, never stored: it can't disagree with price × quantity.</summary>
    public Money LineTotal => new(UnitPrice.Amount * Quantity, UnitPrice.Currency);
}

/// <summary>What <see cref="Order.Place"/> needs per line: the snapshot to copy.</summary>
public sealed record OrderLine(ProductId ProductId, string Sku, string ProductName, Money UnitPrice, int Quantity);
