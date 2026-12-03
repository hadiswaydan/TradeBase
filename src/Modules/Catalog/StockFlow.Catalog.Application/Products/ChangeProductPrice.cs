using FluentValidation;
using StockFlow.BuildingBlocks.Application;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Catalog.Application.Products;

public sealed record ChangeProductPriceCommand(Guid ProductId, decimal Price);

public sealed class ChangeProductPriceValidator : AbstractValidator<ChangeProductPriceCommand>
{
    public ChangeProductPriceValidator()
    {
        RuleFor(command => command.ProductId).NotEmpty();
        RuleFor(command => command.Price)
            .GreaterThan(0)
            .Must(Money.HasValidPrecision)
            .WithMessage($"Price can have at most {Money.DecimalPlaces} decimal places.");
    }
}

/// <summary>
/// Changes the current price. Allowed for archived products too. Past orders are unaffected:
/// they hold their own copy of the price. Steps explained in <see cref="CreateProductHandler"/>.
/// </summary>
public sealed class ChangeProductPriceHandler(
    IValidator<ChangeProductPriceCommand> validator,
    IProductRepository products,
    IUnitOfWork unitOfWork,
    StoreSettings store)
{
    public async Task<Result> HandleAsync(ChangeProductPriceCommand command, CancellationToken cancellationToken)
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

        product.ChangePrice(new Money(command.Price, store.Currency));
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
