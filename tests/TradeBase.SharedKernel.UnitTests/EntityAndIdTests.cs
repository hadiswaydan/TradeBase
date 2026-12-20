using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.SharedKernel.UnitTests;

public class EntityAndIdTests
{
    [Fact]
    public void Entities_WithTheSameId_AreEqual_EvenIfOtherDataDiffers()
    {
        var id = ProductId.New();

        var first = new TestEntity(id, "first");
        var second = new TestEntity(id, "second");

        Assert.Equal(first, second);
        Assert.True(first == second);
    }

    [Fact]
    public void Entities_WithDifferentIds_AreNotEqual()
    {
        var first = new TestEntity(ProductId.New(), "same");
        var second = new TestEntity(ProductId.New(), "same");

        Assert.NotEqual(first, second);
        Assert.True(first != second);
    }

    [Fact]
    public void Ids_WithTheSameValue_AreEqual()
    {
        var value = Guid.CreateVersion7();

        Assert.Equal(new ProductId(value), new ProductId(value));
    }

    [Fact]
    public void Id_CannotBeEmpty()
    {
        Assert.Throws<ArgumentException>(() => new ProductId(Guid.Empty));
    }

    [Fact]
    public void NewIds_AreUniqueAndVersion7()
    {
        var first = OrderId.New();
        var second = OrderId.New();

        Assert.NotEqual(first, second);
        Assert.Equal(7, first.Value.Version);
    }

    private sealed class TestEntity(ProductId id, string name) : Entity<ProductId>(id)
    {
        public string Name { get; } = name;
    }
}
