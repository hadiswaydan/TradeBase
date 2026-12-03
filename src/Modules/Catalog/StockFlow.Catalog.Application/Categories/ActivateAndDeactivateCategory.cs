using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Catalog.Application.Categories;

public sealed record DeactivateCategoryCommand(Guid CategoryId);

public sealed record ActivateCategoryCommand(Guid CategoryId);

public sealed class DeactivateCategoryValidator : AbstractValidator<DeactivateCategoryCommand>
{
    public DeactivateCategoryValidator() => RuleFor(command => command.CategoryId).NotEmpty();
}

public sealed class ActivateCategoryValidator : AbstractValidator<ActivateCategoryCommand>
{
    public ActivateCategoryValidator() => RuleFor(command => command.CategoryId).NotEmpty();
}

/// <summary>
/// Stops new products from joining the category. Products already in it stay orderable: they
/// are not touched. Idempotent.
/// </summary>
public sealed class DeactivateCategoryHandler(
    IValidator<DeactivateCategoryCommand> validator,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(DeactivateCategoryCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        return await CategoryStatusChange.ApplyAsync(
            categories, unitOfWork, command.CategoryId, category => category.Deactivate(), cancellationToken);
    }
}

/// <summary>Lets products join the category again. Idempotent.</summary>
public sealed class ActivateCategoryHandler(
    IValidator<ActivateCategoryCommand> validator,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(ActivateCategoryCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        return await CategoryStatusChange.ApplyAsync(
            categories, unitOfWork, command.CategoryId, category => category.Activate(), cancellationToken);
    }
}

internal static class CategoryStatusChange
{
    public static async Task<Result> ApplyAsync(
        ICategoryRepository categories,
        IUnitOfWork unitOfWork,
        Guid categoryId,
        Action<Category> change,
        CancellationToken cancellationToken)
    {
        var category = await categories.GetByIdAsync(new CategoryId(categoryId), cancellationToken);
        if (category is null)
        {
            return CatalogErrors.CategoryNotFound(categoryId);
        }

        change(category);
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
