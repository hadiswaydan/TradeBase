namespace StockFlow.Catalog.Application;

/// <summary>
/// Names of the unique indexes the use cases react to. Infrastructure creates the indexes with
/// these exact names; use cases match them when the database rejects a duplicate (D6).
/// Defined here, not in Infrastructure, because Application can't reference Infrastructure.
/// </summary>
public static class CatalogConstraints
{
    public const string ProductSkuIndex = "IX_Products_Sku";
    public const string CategoryNameIndex = "IX_Categories_Name";
}
