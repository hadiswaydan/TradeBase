using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Products;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Catalog.Application.Products;

/// <summary>Name and description only. The SKU never changes; price and category have their own use cases.</summary>
public sealed record UpdateProductDetailsCommand(Guid ProductId, string Name, string Description);

public sealed class UpdateProductDetailsValidator : AbstractValidator<UpdateProductDetailsCommand>
{
    public UpdateProductDetailsValidator()
    {
        RuleFor(command => command.ProductId).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(command => command.Description).NotEmpty().MaximumLength(Product.DescriptionMaxLength);
    }
}

public sealed class UpdateProductDetailsHandler(
    IValidator<UpdateProductDetailsCommand> validator,
    IProductRepository products,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(UpdateProductDetailsCommand command, CancellationToken cancellationToken)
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

        product.Rename(command.Name);
        product.ChangeDescription(command.Description);
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
