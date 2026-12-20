using FluentValidation;
using TradeBase.BuildingBlocks.Application;
using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Catalog.Application.Abstractions;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Catalog.Application.Products;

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
