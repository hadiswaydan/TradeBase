using TradeBase.BuildingBlocks.Application;
using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Catalog.Application;
using TradeBase.Catalog.Application.Products;
using TradeBase.Catalog.Domain.Categories;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Catalog.UnitTests.TestData;

namespace TradeBase.Catalog.UnitTests.Application;

public class CreateProductHandlerTests
{
    private readonly FakeProductRepository _products = new();
    private readonly FakeCategoryRepository _categories = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Category _category = Category.Create("Keyboards", "Input devices");

    public CreateProductHandlerTests() => _categories.Add(_category);

    [Fact]
    public async Task ValidCommand_AddsTheProduct_InTheStoreCurrency_AndCommits()
    {
        var result = await Handler().HandleAsync(Command(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var product = Assert.Single(_products.Products);
        Assert.Equal(result.Value, product.Id.Value);
        Assert.Equal(Eur(50m), product.Price);
        Assert.Equal(1, _unitOfWork.Commits);
    }

    [Fact]
    public async Task InvalidCommand_FailsValidation_AndTouchesNothing()
    {
        var result = await Handler().HandleAsync(Command(price: 10.505m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ValidationExtensions.ValidationFailedCode, result.Error.Code);
        Assert.Empty(_products.Products);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task ExistingSku_IsRejected_RegardlessOfCase()
    {
        _products.Add(AnyProduct(sku: "KB-001"));

        var result = await Handler().HandleAsync(Command(sku: "kb-001"), CancellationToken.None);

        Assert.Equal(CatalogErrors.SkuTaken("KB-001"), result.Error);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task SkuTakenByARaceAtCommit_ReturnsTheSameErrorAsTheCheck()
    {
        // Another request inserted KB-001 after our check passed; the unique index catches it.
        _unitOfWork.FailWith = new UniqueConstraintViolationException(
            CatalogConstraints.ProductSkuIndex, new InvalidOperationException("duplicate"));

        var result = await Handler().HandleAsync(Command(), CancellationToken.None);

        Assert.Equal(CatalogErrors.SkuTaken("KB-001"), result.Error);
    }

    [Fact]
    public async Task UnknownCategory_IsRejected()
    {
        var unknown = Guid.CreateVersion7();

        var result = await Handler().HandleAsync(Command(categoryId: unknown), CancellationToken.None);

        Assert.Equal(CatalogErrors.CategoryNotFound(unknown), result.Error);
    }

    [Fact]
    public async Task InactiveCategory_IsRejected()
    {
        _category.Deactivate();

        var result = await Handler().HandleAsync(Command(), CancellationToken.None);

        Assert.Equal(CatalogErrors.CategoryInactive(_category.Id.Value), result.Error);
        Assert.Empty(_products.Products);
    }

    private CreateProductHandler Handler() =>
        new(new CreateProductValidator(), _products, _categories, _unitOfWork, new StoreSettings(Euro));

    private CreateProductCommand Command(string sku = "KB-001", decimal price = 50m, Guid? categoryId = null) =>
        new(sku, "Keyboard", "Mechanical keyboard", price, categoryId ?? _category.Id.Value);
}

public class ChangeProductPriceHandlerTests
{
    private readonly FakeProductRepository _products = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task ChangesThePrice_AndCommits()
    {
        var product = AnyProduct(price: 50m);
        _products.Add(product);

        var result = await Handler().HandleAsync(new ChangeProductPriceCommand(product.Id.Value, 45.99m), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Eur(45.99m), product.Price);
        Assert.Equal(1, _unitOfWork.Commits);
    }

    [Fact]
    public async Task UnknownProduct_IsNotFound()
    {
        var unknown = ProductId.New().Value;

        var result = await Handler().HandleAsync(new ChangeProductPriceCommand(unknown, 10m), CancellationToken.None);

        Assert.Equal(CatalogErrors.ProductNotFound(unknown), result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task NonPositivePrice_FailsValidation(decimal price)
    {
        var product = AnyProduct();
        _products.Add(product);

        var result = await Handler().HandleAsync(new ChangeProductPriceCommand(product.Id.Value, price), CancellationToken.None);

        Assert.Equal(ValidationExtensions.ValidationFailedCode, result.Error.Code);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    private ChangeProductPriceHandler Handler() =>
        new(new ChangeProductPriceValidator(), _products, _unitOfWork, new StoreSettings(Euro));
}
