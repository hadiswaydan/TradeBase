using TradeBase.Catalog.Domain.Categories;
using TradeBase.Catalog.Domain.Products;
using static TradeBase.Catalog.UnitTests.TestData;

namespace TradeBase.Catalog.UnitTests.Domain;

public class ProductTests
{
    [Fact]
    public void Create_IsActiveAndOrderable_WithTrimmedText()
    {
        var categoryId = CategoryId.New();

        var product = Product.Create(new Sku("kb-001"), "  Keyboard  ", "  Mechanical  ", Eur(50m), categoryId);

        Assert.Equal("KB-001", product.Sku.Value);
        Assert.Equal("Keyboard", product.Name);
        Assert.Equal("Mechanical", product.Description);
        Assert.Equal(Eur(50m), product.Price);
        Assert.Equal(categoryId, product.CategoryId);
        Assert.Equal(ProductStatus.Active, product.Status);
        Assert.True(product.IsOrderable);
    }

    [Fact]
    public void Create_WithAZeroPrice_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Product.Create(new Sku("KB-001"), "Keyboard", "Mechanical", Eur(0m), CategoryId.New()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithABlankName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() =>
            Product.Create(new Sku("KB-001"), name, "Mechanical", Eur(50m), CategoryId.New()));
    }

    [Fact]
    public void Create_WithATooLongName_Throws()
    {
        var name = new string('x', Product.NameMaxLength + 1);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Product.Create(new Sku("KB-001"), name, "Mechanical", Eur(50m), CategoryId.New()));
    }

    [Fact]
    public void ChangePrice_SetsTheNewPrice()
    {
        var product = AnyProduct(price: 50m);

        product.ChangePrice(Eur(45.99m));

        Assert.Equal(Eur(45.99m), product.Price);
    }

    [Fact]
    public void ChangePrice_IsAllowedOnArchivedProducts()
    {
        var product = AnyProduct(price: 50m);
        product.Archive();

        product.ChangePrice(Eur(40m));

        Assert.Equal(Eur(40m), product.Price);
        Assert.Equal(ProductStatus.Archived, product.Status);
    }

    [Fact]
    public void ChangePrice_ToZero_Throws()
    {
        var product = AnyProduct(price: 50m);

        Assert.Throws<ArgumentOutOfRangeException>(() => product.ChangePrice(Eur(0m)));
        Assert.Equal(Eur(50m), product.Price);
    }

    [Fact]
    public void Archive_MakesItNotOrderable_AndIsIdempotent()
    {
        var product = AnyProduct();

        product.Archive();
        product.Archive();

        Assert.Equal(ProductStatus.Archived, product.Status);
        Assert.False(product.IsOrderable);
    }

    [Fact]
    public void Activate_BringsAnArchivedProductBack()
    {
        var product = AnyProduct();
        product.Archive();

        product.Activate();

        Assert.True(product.IsOrderable);
    }

    [Fact]
    public void MoveToCategory_ChangesTheCategory()
    {
        var product = AnyProduct();
        var newCategory = CategoryId.New();

        product.MoveToCategory(newCategory);

        Assert.Equal(newCategory, product.CategoryId);
    }
}

public class SkuTests
{
    [Fact]
    public void Sku_IsTrimmedAndUpperCased()
    {
        Assert.Equal(new Sku("KB-001"), new Sku("  kb-001 "));
    }

    [Theory]
    [InlineData("K")]
    [InlineData("-KB")]
    [InlineData("KB--01")]
    [InlineData("KB_01")]
    [InlineData("KB 01")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456")]
    public void InvalidSkus_AreRejected(string value)
    {
        Assert.False(Sku.IsValid(value));
        Assert.Throws<ArgumentException>(() => new Sku(value));
    }
}

public class CategoryTests
{
    [Fact]
    public void Create_IsActive()
    {
        var category = Category.Create("  Keyboards ", "Input devices");

        Assert.True(category.IsActive);
        Assert.Equal("Keyboards", category.Name);
    }

    [Fact]
    public void Deactivate_AndActivate_AreIdempotent()
    {
        var category = Category.Create("Keyboards", "Input devices");

        category.Deactivate();
        category.Deactivate();
        Assert.False(category.IsActive);

        category.Activate();
        category.Activate();
        Assert.True(category.IsActive);
    }

    [Fact]
    public void Create_WithABlankDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() => Category.Create("Keyboards", " "));
    }
}
