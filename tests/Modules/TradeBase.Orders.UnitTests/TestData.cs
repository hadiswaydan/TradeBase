using TradeBase.Orders.Domain.Quotes;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Orders.UnitTests;

/// <summary>Shared building blocks so each test shows only what matters to it.</summary>
internal static class TestData
{
    /// <summary>A fixed point in time. Domain methods take <c>now</c> as a parameter (F3).</summary>
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    public static readonly Currency Euro = new("EUR");

    public static Money Eur(decimal amount) => new(amount, Euro);

    public static readonly CustomerId Customer = CustomerId.New();

    /// <summary>The customer's user who places, cancels and pays.</summary>
    public static readonly UserId User = UserId.New();

    /// <summary>The employee who moves the order through fulfillment.</summary>
    public static readonly UserId Clerk = UserId.New();

    public static RequestedProduct Wanted(ProductId productId, int quantity, decimal price, bool orderable = true) =>
        new(productId, "SKU-" + productId.Value.ToString()[..4].ToUpperInvariant(), "Product " + productId, Eur(price), orderable, quantity);

    public static WarehouseStock Stock(WarehouseId warehouseId, int priority, params (ProductId Product, int Available)[] available) =>
        new(warehouseId, priority, available.ToDictionary(row => row.Product, row => row.Available));
}
