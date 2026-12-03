using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Catalog.Application.Categories;

public sealed record UpdateCategoryCommand(Guid CategoryId, string Name, string Description);

public sealed class UpdateCategoryValidator : AbstractValidator<UpdateCategoryCommand>
{
    public UpdateCategoryValidator()
    {
        RuleFor(command => command.CategoryId).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Category.NameMaxLength);
        RuleFor(command => command.Description).NotEmpty().MaximumLength(Category.DescriptionMaxLength);
    }
}

/// <summary>Renames and redescribes a category. A new name must not belong to another category.</summary>
public sealed class UpdateCategoryHandler(
    IValidator<UpdateCategoryCommand> validator,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(UpdateCategoryCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        var categoryId = new CategoryId(command.CategoryId);
        var category = await categories.GetByIdAsync(categoryId, cancellationToken);
        if (category is null)
        {
            return CatalogErrors.CategoryNotFound(command.CategoryId);
        }

        // Excluding itself, so keeping the same name (or changing only its case) is allowed.
        var name = command.Name.Trim();
        if (await categories.NameExistsAsync(name, excluding: categoryId, cancellationToken))
        {
            return CatalogErrors.CategoryNameTaken(name);
        }

        category.Rename(name);
        category.ChangeDescription(command.Description);

        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == CatalogConstraints.CategoryNameIndex)
        {
            return CatalogErrors.CategoryNameTaken(name);
        }

        return Result.Success();
    }
}
