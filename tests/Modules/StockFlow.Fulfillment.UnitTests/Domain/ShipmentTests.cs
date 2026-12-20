using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Fulfillment.UnitTests.Domain;

public sealed class ShipmentTests
{
    [Fact]
    public void A_new_shipment_is_pending_with_every_item()
    {
        var first = TestData.Item(2);
        var second = TestData.Item(1);

        var shipment = TestData.PendingShipment(first, second);

        Assert.Equal(ShipmentStatus.Pending, shipment.Status);
        Assert.Equal([first, second], shipment.Items);
        Assert.Null(shipment.TrackingNumber);
        Assert.Null(shipment.ShippedAt);
    }

    [Fact]
    public void A_shipment_without_items_is_a_bug()
    {
        Assert.Throws<ArgumentException>(() =>
            Shipment.Create(OrderId.New(), CustomerId.New(), WarehouseId.New(), [], TestData.Now));
    }

    [Fact]
    public void The_same_order_item_twice_is_a_bug()
    {
        var item = TestData.Item();

        Assert.Throws<ArgumentException>(() => TestData.PendingShipment(item, item with { Quantity = 3 }));
    }

    [Fact]
    public void A_zero_quantity_is_a_bug()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestData.PendingShipment(TestData.Item(0)));
    }

    [Fact]
    public void The_steps_go_pending_picking_packed_shipped_delivered()
    {
        var shipment = TestData.PendingShipment();
        var shippedAt = TestData.Now.AddHours(2);
        var deliveredAt = TestData.Now.AddDays(2);

        Assert.True(shipment.StartPicking().IsSuccess);
        Assert.True(shipment.MarkPacked().IsSuccess);
        Assert.True(shipment.Ship(TestData.Tracking, shippedAt).IsSuccess);
        Assert.True(shipment.MarkDelivered(deliveredAt).IsSuccess);

        Assert.Equal(ShipmentStatus.Delivered, shipment.Status);
        Assert.Equal(TestData.Tracking, shipment.TrackingNumber);
        Assert.Equal(shippedAt, shipment.ShippedAt);
        Assert.Equal(deliveredAt, shipment.DeliveredAt);
    }

    [Fact]
    public void Packing_before_picking_is_refused()
    {
        var shipment = TestData.PendingShipment();

        var result = shipment.MarkPacked();

        Assert.Equal("Fulfillment.InvalidStatusTransition", result.Error.Code);
        Assert.Equal(ShipmentStatus.Pending, shipment.Status);
    }

    [Fact]
    public void Shipping_before_packing_is_refused()
    {
        var shipment = TestData.PendingShipment();
        shipment.StartPicking();

        var result = shipment.Ship(TestData.Tracking, TestData.Now);

        Assert.Equal("Fulfillment.InvalidStatusTransition", result.Error.Code);
        Assert.Null(shipment.TrackingNumber);
    }

    [Fact]
    public void Shipping_twice_is_refused_because_it_moves_stock()
    {
        var shipment = TestData.ShippedShipment();

        var result = shipment.Ship(new TrackingNumber("OTHER-123"), TestData.Now.AddHours(1));

        Assert.True(result.IsFailure);
        Assert.Equal(TestData.Tracking, shipment.TrackingNumber);
    }

    [Fact]
    public void Shipping_raises_ShipmentShipped_for_the_outbox_once()
    {
        var shipment = TestData.PackedShipment();
        var shippedAt = TestData.Now.AddHours(2);

        shipment.Ship(TestData.Tracking, shippedAt);
        shipment.Ship(new TrackingNumber("OTHER-123"), shippedAt.AddHours(1));
        shipment.MarkDelivered(shippedAt.AddDays(1));

        var shipped = Assert.IsType<ShipmentShipped>(Assert.Single(shipment.DomainEvents));
        Assert.Equal(
            new ShipmentShipped(shipment.Id, shipment.OrderId, shipment.CustomerId, TestData.Tracking, shippedAt),
            shipped);
    }

    [Fact]
    public void Repeating_picking_packing_or_delivery_changes_nothing()
    {
        var picking = TestData.PendingShipment();
        picking.StartPicking();
        Assert.True(picking.StartPicking().IsSuccess);

        var packed = TestData.PackedShipment();
        Assert.True(packed.MarkPacked().IsSuccess);

        var delivered = TestData.ShippedShipment();
        delivered.MarkDelivered(TestData.Now.AddDays(1));
        Assert.True(delivered.MarkDelivered(TestData.Now.AddDays(5)).IsSuccess);
        Assert.Equal(TestData.Now.AddDays(1), delivered.DeliveredAt);
    }

    [Fact]
    public void Delivering_before_shipping_is_refused()
    {
        var shipment = TestData.PackedShipment();

        Assert.True(shipment.MarkDelivered(TestData.Now).IsFailure);
        Assert.Null(shipment.DeliveredAt);
    }

    [Theory]
    [InlineData(" 1z999aa10123456784 ", "1Z999AA10123456784")]
    [InlineData("dhl-42", "DHL-42")]
    public void A_tracking_number_is_trimmed_and_upper_case(string input, string stored)
    {
        Assert.Equal(stored, new TrackingNumber(input).Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_tracking_number_is_invalid(string? value)
    {
        Assert.False(TrackingNumber.IsValid(value));
    }

    [Fact]
    public void A_tracking_number_longer_than_the_maximum_is_invalid()
    {
        Assert.False(TrackingNumber.IsValid(new string('A', TrackingNumber.MaxLength + 1)));
        Assert.True(TrackingNumber.IsValid(new string('A', TrackingNumber.MaxLength)));
    }
}
