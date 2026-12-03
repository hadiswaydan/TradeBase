using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Catalog.Application.Categories;

public sealed record CreateCategoryCommand(string Name, string Description);

public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Category.NameMaxLength);
        RuleFor(command => command.Description).NotEmpty().MaximumLength(Category.DescriptionMaxLength);
    }
}

/// <summary>
/// Creates an active category with a unique name. Uniqueness works like SKU (D6): checked here,
/// guaranteed by a unique index. Steps explained in <see cref="Products.CreateProductHandler"/>.
/// </summary>
public sealed class CreateCategoryHandler(
    IValidator<CreateCategoryCommand> validator,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<Guid>> HandleAsync(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var name = command.Name.Trim();
        if (await categories.NameExistsAsync(name, excluding: null, cancellationToken))
        {
            return CatalogErrors.CategoryNameTaken(name);
        }

        var category = Category.Create(name, command.Description);
        categories.Add(category);

        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == CatalogConstraints.CategoryNameIndex)
        {
            return CatalogErrors.CategoryNameTaken(name);
        }

        return category.Id.Value;
    }
}
