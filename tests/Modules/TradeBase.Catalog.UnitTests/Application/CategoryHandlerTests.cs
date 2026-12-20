using TradeBase.Catalog.Application;
using TradeBase.Catalog.Application.Categories;
using TradeBase.Catalog.Application.Products;
using TradeBase.Catalog.Domain.Categories;
using static TradeBase.Catalog.UnitTests.TestData;

namespace TradeBase.Catalog.UnitTests.Application;

public class CategoryHandlerTests
{
    private readonly FakeCategoryRepository _categories = new();
    private readonly FakeProductRepository _products = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task CreateCategory_WithANameInUse_IsRejected_RegardlessOfCase()
    {
        _categories.Add(Category.Create("Keyboards", "Input devices"));
        var handler = new CreateCategoryHandler(new CreateCategoryValidator(), _categories, _unitOfWork);

        var result = await handler.HandleAsync(new CreateCategoryCommand("keyboards", "Duplicate"), CancellationToken.None);

        Assert.Equal(CatalogErrors.CategoryNameTaken("keyboards"), result.Error);
    }

    [Fact]
    public async Task UpdateCategory_KeepingItsOwnName_IsAllowed()
    {
        var category = Category.Create("Keyboards", "Input devices");
        _categories.Add(category);
        var handler = new UpdateCategoryHandler(new UpdateCategoryValidator(), _categories, _unitOfWork);

        var result = await handler.HandleAsync(
            new UpdateCategoryCommand(category.Id.Value, "Keyboards", "Updated description"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Updated description", category.Description);
    }

    [Fact]
    public async Task DeactivatingACategory_LeavesItsProductsOrderable()
    {
        var category = Category.Create("Keyboards", "Input devices");
        _categories.Add(category);
        var product = AnyProduct(categoryId: category.Id);
        _products.Add(product);
        var handler = new DeactivateCategoryHandler(new DeactivateCategoryValidator(), _categories, _unitOfWork);

        var result = await handler.HandleAsync(new DeactivateCategoryCommand(category.Id.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(category.IsActive);
        Assert.True(product.IsOrderable);
    }

    [Fact]
    public async Task MovingAProductIntoAnInactiveCategory_IsRejected()
    {
        var target = Category.Create("Mice", "Pointing devices");
        target.Deactivate();
        _categories.Add(target);
        var product = AnyProduct();
        _products.Add(product);
        var handler = new MoveProductToCategoryHandler(new MoveProductToCategoryValidator(), _products, _categories, _unitOfWork);

        var result = await handler.HandleAsync(
            new MoveProductToCategoryCommand(product.Id.Value, target.Id.Value),
            CancellationToken.None);

        Assert.Equal(CatalogErrors.CategoryInactive(target.Id.Value), result.Error);
        Assert.NotEqual(target.Id, product.CategoryId);
    }
}
