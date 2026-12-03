namespace StockFlow.Catalog.Domain.Products;

/// <summary>
/// <code>
///          Archive()
///  Active ──────────► Archived
///    ▲                   │
///    └─── Activate() ────┘
/// </code>
/// There is no Draft state: a product gets its price when it is created, so every active
/// product has a price (spec 1.1.3).
/// </summary>
public enum ProductStatus
{
    /// <summary>Visible in the catalog and orderable.</summary>
    Active,

    /// <summary>Hidden and not orderable (spec 1.1.6). Never deleted: orders and stock refer to it.</summary>
    Archived,
}
