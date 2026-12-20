using TradeBase.SharedKernel.Results;

namespace TradeBase.Catalog.Application;

/// <summary>
/// Every expected failure Catalog's use cases can report (F1). They live in the application
/// layer because each needs data a single aggregate can't see: other products, another
/// aggregate, or whether a row exists at all. The Catalog domain itself never fails.
/// </summary>
public static class CatalogErrors
{
    public static Error ProductNotFound(Guid productId) =>
        Error.NotFound("Catalog.ProductNotFound", $"Product {productId} does not exist.");

    public static Error CategoryNotFound(Guid categoryId) =>
        Error.NotFound("Catalog.CategoryNotFound", $"Category {categoryId} does not exist.");

    public static Error CategoryInactive(Guid categoryId) =>
        Error.BusinessRule("Catalog.CategoryInactive", $"Category {categoryId} is inactive, so products can't be added to it.");

    public static Error SkuTaken(string sku) =>
        Error.Conflict("Catalog.SkuTaken", $"A product with SKU '{sku}' already exists.");

    public static Error CategoryNameTaken(string name) =>
        Error.Conflict("Catalog.CategoryNameTaken", $"A category named '{name}' already exists.");
}
