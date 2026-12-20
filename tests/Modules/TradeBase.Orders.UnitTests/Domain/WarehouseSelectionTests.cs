using TradeBase.Orders.Domain.Quotes;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Orders.UnitTests.TestData;

namespace TradeBase.Orders.UnitTests.Domain;

/// <summary>The warehouse selection rules of spec section 2, one test per rule.</summary>
public class WarehouseSelectionTests
{
    private static readonly ProductId Keyboard = ProductId.New();
    private static readonly ProductId Mouse = ProductId.New();
    private static readonly ProductId Monitor = ProductId.New();

    [Fact]
    public void TheSpecExample_WarehouseB_WinsWithTheHigherValue()
    {
        // Spec section 2: A can supply $400 (6 keyboards + 5 mice), B $900 (10 keyboards + 2 monitors).
        RequestedProduct[] request = [Wanted(Keyboard, 10, 50m), Wanted(Mouse, 5, 20m), Wanted(Monitor, 3, 200m)];
        var a = WarehouseId.New();
        var b = WarehouseId.New();

        var offer = WarehouseSelection.Choose(request, [
            Stock(a, 1, (Keyboard, 6), (Mouse, 5), (Monitor, 0)),
            Stock(b, 2, (Keyboard, 10), (Mouse, 0), (Monitor, 2)),
        ]);

        Assert.NotNull(offer);
        Assert.Equal(b, offer.WarehouseId);
        Assert.Equal(900m, offer.Value);
        Assert.Equal(10, offer.Offered[Keyboard]);
        Assert.Equal(0, offer.Offered[Mouse]);
        Assert.Equal(2, offer.Offered[Monitor]);
    }

    [Fact]
    public void HigherValue_Wins_EvenWithFewerProducts()
    {
        RequestedProduct[] request = [Wanted(Keyboard, 2, 50m), Wanted(Mouse, 5, 20m)];
        var onlyKeyboards = WarehouseId.New();
        var both = WarehouseId.New();

        // onlyKeyboards: 2 × 50 = 100, one product. both: 50 + 2 × 20 = 90, two products.
        var offer = WarehouseSelection.Choose(request, [
            Stock(both, 1, (Keyboard, 1), (Mouse, 2)),
            Stock(onlyKeyboards, 2, (Keyboard, 2)),
        ]);

        Assert.Equal(onlyKeyboards, offer!.WarehouseId);
    }

    [Fact]
    public void EqualValue_MoreDistinctProducts_Wins()
    {
        RequestedProduct[] request = [Wanted(Keyboard, 2, 40m), Wanted(Mouse, 5, 20m)];
        var onlyKeyboards = WarehouseId.New();
        var both = WarehouseId.New();

        // Both worth 80: 2 × 40, or 40 + 2 × 20. "both" has the worse priority but more products.
        var offer = WarehouseSelection.Choose(request, [
            Stock(onlyKeyboards, 1, (Keyboard, 2)),
            Stock(both, 2, (Keyboard, 1), (Mouse, 2)),
        ]);

        Assert.Equal(both, offer!.WarehouseId);
    }

    [Fact]
    public void FullTie_LowerPriorityNumber_Wins()
    {
        RequestedProduct[] request = [Wanted(Keyboard, 3, 50m)];
        var second = WarehouseId.New();
        var first = WarehouseId.New();

        var offer = WarehouseSelection.Choose(request, [Stock(second, 2, (Keyboard, 3)), Stock(first, 1, (Keyboard, 3))]);

        Assert.Equal(first, offer!.WarehouseId);
    }

    [Fact]
    public void Offered_NeverExceeds_Requested()
    {
        var offer = WarehouseSelection.Evaluate([Wanted(Keyboard, 4, 50m)], Stock(WarehouseId.New(), 1, (Keyboard, 100)));

        Assert.Equal(4, offer.Offered[Keyboard]);
    }

    [Fact]
    public void ArchivedProducts_AreOffered_Zero()
    {
        var offer = WarehouseSelection.Evaluate(
            [Wanted(Keyboard, 4, 50m, orderable: false), Wanted(Mouse, 1, 20m)],
            Stock(WarehouseId.New(), 1, (Keyboard, 100), (Mouse, 100)));

        Assert.Equal(0, offer.Offered[Keyboard]);
        Assert.Equal(20m, offer.Value);
    }

    [Fact]
    public void NothingAnywhere_ReturnsNull()
    {
        var offer = WarehouseSelection.Choose([Wanted(Keyboard, 4, 50m)], [Stock(WarehouseId.New(), 1, (Keyboard, 0))]);

        Assert.Null(offer);
    }
}
