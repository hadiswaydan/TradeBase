using FluentValidation;
using TradeBase.BuildingBlocks.Application.Queries;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Catalog.Application.Abstractions;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Catalog.Application.Queries;

/// <summary>
/// Read use cases. They never load aggregates or call the unit of work: they ask the read store
/// for flat records and return them. Thin on purpose; they give the API the same
/// "call a handler, get a Result" shape as the write side.
/// </summary>
public sealed class GetProductHandler(ICatalogReadStore readStore)
{
    public async Task<Result<ProductDetails>> HandleAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await readStore.GetProductAsync(productId, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound(productId);
        }

        return product;
    }
}

public sealed record BrowseProductsQuery(Guid? CategoryId, int Page = 1, int PageSize = 20);

public sealed class BrowseProductsValidator : AbstractValidator<BrowseProductsQuery>
{
    public const int MaxPageSize = 100;

    public BrowseProductsValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}

/// <summary>
/// The customer-facing catalog: active products only. Products in a deactivated category still
/// appear, because they are still orderable.
/// </summary>
public sealed class BrowseProductsHandler(IValidator<BrowseProductsQuery> validator, ICatalogReadStore readStore)
{
    public async Task<Result<PagedResult<ProductSummary>>> HandleAsync(
        BrowseProductsQuery query,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(query, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        return await readStore.BrowseActiveProductsAsync(query.CategoryId, query.Page, query.PageSize, cancellationToken);
    }
}

public sealed class ListCategoriesHandler(ICatalogReadStore readStore)
{
    public async Task<Result<IReadOnlyList<CategorySummary>>> HandleAsync(
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var categories = await readStore.ListCategoriesAsync(includeInactive, cancellationToken);
        return Result<IReadOnlyList<CategorySummary>>.Success(categories);
    }
}
