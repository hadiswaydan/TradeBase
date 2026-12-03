using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Products;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Catalog.Application.Products;

/// <summary>
/// Two use cases in one file because they are mirror images. Each is still its own command:
/// "archive" and "activate" are business intents, not a generic status setter.
/// </summary>
public sealed record ArchiveProductCommand(Guid ProductId);

public sealed record ActivateProductCommand(Guid ProductId);

public sealed class ArchiveProductValidator : AbstractValidator<ArchiveProductCommand>
{
    public ArchiveProductValidator() => RuleFor(command => command.ProductId).NotEmpty();
}

public sealed class ActivateProductValidator : AbstractValidator<ActivateProductCommand>
{
    public ActivateProductValidator() => RuleFor(command => command.ProductId).NotEmpty();
}

/// <summary>Stops a product from being ordered. Idempotent: archiving twice succeeds.</summary>
public sealed class ArchiveProductHandler(
    IValidator<ArchiveProductCommand> validator,
    IProductRepository products,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(ArchiveProductCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        return await ProductStatusChange.ApplyAsync(
            products, unitOfWork, command.ProductId, product => product.Archive(), cancellationToken);
    }
}

/// <summary>Makes an archived product orderable again. Idempotent.</summary>
public sealed class ActivateProductHandler(
    IValidator<ActivateProductCommand> validator,
    IProductRepository products,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(ActivateProductCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        return await ProductStatusChange.ApplyAsync(
            products, unitOfWork, command.ProductId, product => product.Activate(), cancellationToken);
    }
}

/// <summary>The load → change → commit steps both handlers share.</summary>
internal static class ProductStatusChange
{
    public static async Task<Result> ApplyAsync(
        IProductRepository products,
        IUnitOfWork unitOfWork,
        Guid productId,
        Action<Product> change,
        CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(productId), cancellationToken);
        if (product is null)
        {
            return CatalogErrors.ProductNotFound(productId);
        }

        change(product);
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
