using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Catalog.Application.Products;

public sealed record MoveProductToCategoryCommand(Guid ProductId, Guid CategoryId);

public sealed class MoveProductToCategoryValidator : AbstractValidator<MoveProductToCategoryCommand>
{
    public MoveProductToCategoryValidator()
    {
        RuleFor(command => command.ProductId).NotEmpty();
        RuleFor(command => command.CategoryId).NotEmpty();
    }
}

/// <summary>
/// Moves a product into another <em>active</em> category. Two aggregates are involved, but only
/// the product changes: the category is just read to check it is active.
/// </summary>
public sealed class MoveProductToCategoryHandler(
    IValidator<MoveProductToCategoryCommand> validator,
    IProductRepository products,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(MoveProductToCategoryCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound(command.ProductId);
        }

        var category = await categories.GetByIdAsync(new CategoryId(command.CategoryId), cancellationToken);
        if (category is null)
        {
            return CatalogErrors.CategoryNotFound(command.CategoryId);
        }

        if (!category.IsActive)
        {
            return CatalogErrors.CategoryInactive(command.CategoryId);
        }

        product.MoveToCategory(category.Id);
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
