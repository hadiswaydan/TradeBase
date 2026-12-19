# Catalog module

Status: **built**, from domain to infrastructure, with unit and integration tests. Its HTTP
endpoints are in the API host ([API](../api.md)). Written after the code, so it describes what exists.

---

## 1. Responsibility

**Catalog answers three questions:**
- *Which products exist?* Inventory asks before receiving stock (I3).
- *What does a product cost right now?* Orders asks when building a checkout quote.
- *Can it be ordered?* Archived products can't (spec 1.1.6).

**Catalog does not:** know stock, remember old prices (orders keep their own copy), or store
image files (deferred, C6).

---

## 2. Decisions

| # | Decision | Why |
|---|---|---|
| **C1** | Product status is `Active` or `Archived`. **No Draft**: a product gets its price at creation. | Simplest way to guarantee "every active product has a price" (spec 1.1.3). |
| **C2** | **Archived products can change price.** `ChangePrice` can't fail, so it returns `void`. | Lets an admin reprice before reactivating. |
| **C3** | Archived products can be reactivated. | Archiving is a business choice, not destruction. |
| **C4** | The SKU never changes. | Staff, movements and past orders refer to it. |
| **C5** | Categories are flat and have unique names (case-insensitive). A deactivated category takes no new products, but its existing products stay orderable. | Keeps v1 simple; deactivating a category shouldn't silently stop sales. |
| **C6** | Product images are deferred to when Blob Storage infrastructure is built. | A technical concern, not a business rule. |
| **C7** | Prices are greater than 0 and have at most 2 decimals. More decimals are **rejected**, never rounded. | A price nobody typed must not reach the database. |
| **C8** | Name and description are required for both products and categories. | Your choice when writing the first version. |
| **C9** | Contracts projects may reference **SharedKernel only**. | `IProductCatalog` must return a `ProductId` and a `Money`. |

---

## 3. Domain

| Type | Kind | Rules |
|---|---|---|
| `Product` | Aggregate root | SKU permanent; price > 0; name ≤ 200; description ≤ 2000; references its category **by ID** |
| `Category` | Aggregate root | Name ≤ 100; description ≤ 1000; created active |
| `Sku` | Value object | Trimmed, upper-case, letters/digits/single hyphens, 2–32 characters |
| `Money`, `Currency` | Value objects, **SharedKernel** | Never negative, ≤ 2 decimals; currency is 3 letters, normalized |
| `CategoryId` | ID | Catalog-only, so not in SharedKernel |

**The domain never fails with a `Result`.** Every Catalog rule is either checkable by a validator
(and thrown if it reaches the domain anyway, F1), or needs data an aggregate can't see. The second
kind is checked in the use cases:

| Rule that needs other data | Checked by | Guaranteed by |
|---|---|---|
| SKU is unique | `CreateProductHandler` | Unique index `IX_Products_Sku` |
| Category name is unique | `CreateCategoryHandler`, `UpdateCategoryHandler` | Unique index `IX_Categories_Name` |
| Category exists and is active | `CreateProductHandler`, `MoveProductToCategoryHandler` | Foreign key (existence only) |

---

## 4. Use cases

Every write follows the same five steps: **validate → load → check rules that need data → call
the domain → commit.** `CreateProductHandler` has the commented reference version.

| Use case | Notes |
|---|---|
| Create / update category | Name uniqueness checked, then guaranteed by the index |
| Activate / deactivate category | Idempotent |
| Create product | Currency comes from `StoreSettings`, never from the client |
| Update product details | Name and description only |
| Change product price | Any status (C2) |
| Move product to category | Target must be active |
| Archive / activate product | Idempotent |
| Get product, browse products, list categories | Read side: no aggregates, no unit of work |

Browse shows active products only, including those in deactivated categories (C5).

---

## 5. Contract: `IProductCatalog`

| Operation | Answer |
|---|---|
| `ProductExistsAsync` | True for archived products too (I3) |
| `GetProductsAsync` | `CatalogProduct(ProductId, Sku, Name, Price, IsOrderable)` per known ID. Unknown IDs are **left out**: callers compare. |

Read-only, so it never needs the caller's unit of work.

---

## 6. Persistence

Schema `catalog`, own migrations (`Persistence/Migrations`), own history table.

| Table | Columns of note | Constraints |
|---|---|---|
| `Categories` | `Name nvarchar(100)` | Unique `IX_Categories_Name` |
| `Products` | `Sku nvarchar(32)`, `PriceAmount decimal(18,2)`, `PriceCurrency nchar(3)`, `Status nvarchar(20)` | Unique `IX_Products_Sku`; FK to `Categories` (restrict); `CHECK PriceAmount > 0` |

- **`Money` is an EF Core complex type:** two columns on `Products`, no table of its own.
- **Strongly typed IDs and `Sku`** are stored as plain values through value converters.
- **Aggregates have a private parameterless constructor** used only by EF Core. Inventory's
  aggregates will need the same when they get persistence.
- **No `RowVersion` on Catalog tables.** Two admins editing the same product at once means the
  last save wins. Acceptable for catalog data; not for stock (D1).

---

## 7. Commands

Create a migration after changing a configuration:

```powershell
dotnet ef migrations add <Name> --project src/Modules/Catalog/StockFlow.Catalog.Infrastructure --output-dir Persistence/Migrations
```

Apply migrations to the local database:

```powershell
dotnet ef database update --project src/Modules/Catalog/StockFlow.Catalog.Infrastructure
```
