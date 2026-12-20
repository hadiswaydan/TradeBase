using FluentValidation;
using TradeBase.BuildingBlocks.Application;
using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Catalog.Application.Abstractions;
using TradeBase.Catalog.Domain.Categories;
using TradeBase.Catalog.Domain.Products;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Catalog.Application.Products;

/// <summary>
/// The input, as primitives: this is what the API will pass in. No currency: it comes from
/// configuration (<see cref="StoreSettings"/>).
/// </summary>
public sealed record CreateProductCommand(string Sku, string Name, string Description, decimal Price, Guid CategoryId);

/// <summary>
/// Everything that can be checked <em>without loading data</em> (F1). The limits come from the
/// domain's own constants, so the rules exist in one place.
/// </summary>
public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(command => command.Sku)
            .Must(Sku.IsValid)
            .WithMessage($"SKU must be {Sku.MinLength}-{Sku.MaxLength} letters or digits, optionally separated by single hyphens.");
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(command => command.Description).NotEmpty().MaximumLength(Product.DescriptionMaxLength);
        RuleFor(command => command.Price)
            .GreaterThan(0)
            .Must(Money.HasValidPrecision)
            .WithMessage($"Price can have at most {Money.DecimalPlaces} decimal places.");
        RuleFor(command => command.CategoryId).NotEmpty();
    }
}

/// <summary>
/// Creates a product. Every Catalog use case follows the same five steps:
/// validate → load → check rules that need data → call the domain → commit.
/// </summary>
public sealed class CreateProductHandler(
    IValidator<CreateProductCommand> validator,
    IProductRepository products,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork,
    StoreSettings store)
{
    public async Task<Result<Guid>> HandleAsync(CreateProductCommand command, CancellationToken cancellationToken)
    {
        // 1. Validate. Malformed input stops here and never reaches the domain.
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        // 2-3. Rules no single aggregate can check, because they need other data.
        var sku = new Sku(command.Sku);
        if (await products.SkuExistsAsync(sku, cancellationToken))
        {
            return CatalogErrors.SkuTaken(sku.Value);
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

        // 4. The domain enforces its own rules (price > 0, lengths) and builds the product.
        var price = new Money(command.Price, store.Currency);
        var product = Product.Create(sku, command.Name, command.Description, price, category.Id);
        products.Add(product);

        // 5. Commit. If another request created the same SKU between our check and now, the
        // unique index rejects it: report the same error as the check above (D6).
        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == CatalogConstraints.ProductSkuIndex)
        {
            return CatalogErrors.SkuTaken(sku.Value);
        }

        return product.Id.Value;
    }
}
