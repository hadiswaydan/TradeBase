using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Fulfillment.UnitTests;

/// <summary>Shared building blocks so each test shows only what matters to it.</summary>
internal static class TestData
{
    /// <summary>A fixed point in time. Domain methods take <c>now</c> as a parameter (F3).</summary>
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    public static readonly TrackingNumber Tracking = new("1Z999AA10123456784");

    public static ShipmentItem Item(int quantity = 1) => new(Guid.NewGuid(), ProductId.New(), quantity);

    public static Shipment PendingShipment(params ShipmentItem[] items)
    {
        if (items.Length == 0)
        {
            items = [Item()];
        }

        return Shipment.Create(OrderId.New(), CustomerId.New(), WarehouseId.New(), items, Now);
    }

    public static Shipment PackedShipment()
    {
        var shipment = PendingShipment();
        shipment.StartPicking();
        shipment.MarkPacked();
        return shipment;
    }

    public static Shipment ShippedShipment()
    {
        var shipment = PackedShipment();
        shipment.Ship(Tracking, Now);
        return shipment;
    }
}
