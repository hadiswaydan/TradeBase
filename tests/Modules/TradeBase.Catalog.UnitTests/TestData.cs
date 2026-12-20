using TradeBase.Catalog.Domain.Categories;
using TradeBase.Catalog.Domain.Products;
using TradeBase.SharedKernel.Domain;

namespace TradeBase.Catalog.UnitTests;

internal static class TestData
{
    public static readonly Currency Euro = new("EUR");

    public static Money Eur(decimal amount) => new(amount, Euro);

    public static Product AnyProduct(string sku = "KB-001", decimal price = 50m, CategoryId? categoryId = null) =>
        Product.Create(new Sku(sku), "Keyboard", "Mechanical keyboard", Eur(price), categoryId ?? CategoryId.New());
}
