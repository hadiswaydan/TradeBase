using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Fulfillment.Application;
using StockFlow.Fulfillment.Application.Queries;
using StockFlow.Fulfillment.Application.Shipments;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.UnitTests.Application;

public sealed class ShipmentUseCaseTests
{
    private readonly FakeShipmentRepository _shipments = new();
    private readonly FakeOrderService _orders = new();
    private readonly FakeInventoryService _inventory = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly TestClock _clock = new();
    private readonly UserId _clerk = UserId.New();

    // ---- Create ------------------------------------------------------------------------------

    [Fact]
    public async Task Creating_a_shipment_copies_every_line_and_moves_the_order_to_processing()
    {
        var first = new OrderLineInfo(Guid.NewGuid(), ProductId.New(), 2);
        var second = new OrderLineInfo(Guid.NewGuid(), ProductId.New(), 1);
        var order = _orders.AddPaidOrder(first, second);

        var result = await CreateAsync(order.OrderId);

        Assert.True(result.IsSuccess);
        var shipment = Assert.Single(_shipments.Shipments);
        Assert.Equal(result.Value, shipment.Id.Value);
        Assert.Equal(order.WarehouseId, shipment.WarehouseId);
        Assert.Equal(order.CustomerId, shipment.CustomerId);
        Assert.Equal(
            [new ShipmentItem(first.OrderItemId, first.ProductId, 2), new ShipmentItem(second.OrderItemId, second.ProductId, 1)],
            shipment.Items);
        Assert.Equal(OrderState.Processing, _orders.StateOf(order.OrderId));
        Assert.Equal(1, _unitOfWork.Commits);
    }

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        var result = await CreateAsync(OrderId.New());

        Assert.Equal("Fulfillment.OrderNotFound", result.Error.Code);
        Assert.Empty(_shipments.Shipments);
    }

    [Theory]
    [InlineData(OrderState.PendingPayment)]
    [InlineData(OrderState.Cancelled)]
    [InlineData(OrderState.Expired)]
    public async Task Only_a_paid_order_can_be_shipped(OrderState state)
    {
        var order = _orders.AddPaidOrder();
        _orders.SetState(order.OrderId, state);

        var result = await CreateAsync(order.OrderId);

        Assert.Equal("Fulfillment.OrderNotReadyToShip", result.Error.Code);
        Assert.Equal(ErrorKind.BusinessRule, result.Error.Kind);
        Assert.Empty(_shipments.Shipments);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task A_second_shipment_for_the_same_order_is_refused()
    {
        var order = _orders.AddPaidOrder();
        await CreateAsync(order.OrderId);

        var again = await CreateAsync(order.OrderId);

        Assert.Equal("Fulfillment.ShipmentAlreadyExists", again.Error.Code);
        Assert.Single(_shipments.Shipments);
    }

    [Fact]
    public async Task Losing_the_race_to_create_becomes_a_concurrency_conflict_so_it_is_retried()
    {
        var order = _orders.AddPaidOrder();
        _unitOfWork.FailWith = new UniqueConstraintViolationException(FulfillmentConstraints.ShipmentPerOrderIndex, new Exception());

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => CreateAsync(order.OrderId));
    }

    // ---- Picking and packing -----------------------------------------------------------------

    [Fact]
    public async Task Picking_and_packing_change_the_shipment_but_not_the_order()
    {
        var order = _orders.AddPaidOrder();
        var shipmentId = (await CreateAsync(order.OrderId)).Value;

        Assert.True((await new StartPickingHandler(_shipments, _unitOfWork).HandleAsync(shipmentId, default)).IsSuccess);
        Assert.True((await new MarkPackedHandler(_shipments, _unitOfWork).HandleAsync(shipmentId, default)).IsSuccess);

        Assert.Equal(ShipmentStatus.Packed, _shipments.Shipments[0].Status);
        Assert.Equal(OrderState.Processing, _orders.StateOf(order.OrderId));
        Assert.Equal(3, _unitOfWork.Commits);
    }

    [Fact]
    public async Task A_step_on_an_unknown_shipment_is_not_found()
    {
        var result = await new StartPickingHandler(_shipments, _unitOfWork).HandleAsync(Guid.NewGuid(), default);

        Assert.Equal("Fulfillment.ShipmentNotFound", result.Error.Code);
    }

    // ---- Shipping ----------------------------------------------------------------------------

    [Fact]
    public async Task Shipping_consumes_the_reservation_and_marks_the_order_shipped_in_one_commit()
    {
        var (order, shipment) = await PackedShipmentAsync();
        var commitsBefore = _unitOfWork.Commits;

        var result = await ShipAsync(shipment.Id.Value, "1z-abc");

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.Shipped, shipment.Status);
        Assert.Equal("1Z-ABC", shipment.TrackingNumber!.Value);
        Assert.Equal([order.OrderId], _inventory.Consumed);
        Assert.Equal(OrderState.Shipped, _orders.StateOf(order.OrderId));

        // The employee is recorded on the stock movements and in the order's history.
        Assert.Equal([_clerk], _inventory.ShippedBy);
        Assert.Equal(_clerk, _orders.Actors[^1]);
        Assert.Equal(commitsBefore + 1, _unitOfWork.Commits);
    }

    [Fact]
    public async Task Shipping_before_packing_touches_no_stock()
    {
        var order = _orders.AddPaidOrder();
        var shipmentId = (await CreateAsync(order.OrderId)).Value;

        var result = await ShipAsync(shipmentId, "1Z-ABC");

        Assert.Equal("Fulfillment.InvalidStatusTransition", result.Error.Code);
        Assert.Empty(_inventory.Consumed);
        Assert.Equal(OrderState.Processing, _orders.StateOf(order.OrderId));
    }

    [Fact]
    public async Task Shipping_twice_consumes_the_stock_once()
    {
        var (_, shipment) = await PackedShipmentAsync();
        await ShipAsync(shipment.Id.Value, "1Z-ABC");

        var again = await ShipAsync(shipment.Id.Value, "1Z-ABC");

        Assert.Equal(ErrorKind.Conflict, again.Error.Kind);
        Assert.Single(_inventory.Consumed);
    }

    [Fact]
    public async Task When_inventory_refuses_nothing_is_committed()
    {
        var (order, shipment) = await PackedShipmentAsync();
        var commitsBefore = _unitOfWork.Commits;
        _inventory.ConsumeFails = Error.BusinessRule("Inventory.ReservationNotActive", "The reservation is no longer active.");

        var result = await ShipAsync(shipment.Id.Value, "1Z-ABC");

        Assert.Equal("Inventory.ReservationNotActive", result.Error.Code);
        Assert.Equal(commitsBefore, _unitOfWork.Commits);
        Assert.Equal(OrderState.Processing, _orders.StateOf(order.OrderId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_tracking_number_is_required(string trackingNumber)
    {
        var (_, shipment) = await PackedShipmentAsync();

        var result = await ShipAsync(shipment.Id.Value, trackingNumber);

        Assert.Equal(ErrorKind.Validation, result.Error.Kind);
        Assert.Equal(ShipmentStatus.Packed, shipment.Status);
    }

    // ---- Delivery ----------------------------------------------------------------------------

    [Fact]
    public async Task Delivery_marks_the_shipment_and_the_order_delivered()
    {
        var (order, shipment) = await PackedShipmentAsync();
        await ShipAsync(shipment.Id.Value, "1Z-ABC");
        _clock.Now = TestData.Now.AddDays(2);

        var result = await new MarkDeliveredHandler(_shipments, _orders, _unitOfWork, _clock).HandleAsync(shipment.Id.Value, _clerk.Value, default);

        Assert.True(result.IsSuccess);
        Assert.Equal(ShipmentStatus.Delivered, shipment.Status);
        Assert.Equal(TestData.Now.AddDays(2), shipment.DeliveredAt);
        Assert.Equal(OrderState.Delivered, _orders.StateOf(order.OrderId));
    }

    // ---- Queue -------------------------------------------------------------------------------

    [Fact]
    public async Task The_queue_lists_paid_orders_and_drops_them_once_a_shipment_starts()
    {
        var waiting = _orders.AddPaidOrder();
        var started = _orders.AddPaidOrder();
        await CreateAsync(started.OrderId);

        var queue = await new ListOrdersAwaitingShipmentHandler(_orders).HandleAsync(null, default);

        var only = Assert.Single(queue);
        Assert.Equal(waiting.OrderId.Value, only.OrderId);
        Assert.Equal(waiting.Lines[0].OrderItemId, only.Lines[0].OrderItemId);
    }

    // ---- Helpers -----------------------------------------------------------------------------

    private Task<Result<Guid>> CreateAsync(OrderId orderId) =>
        new CreateShipmentHandler(new CreateShipmentValidator(), _shipments, _orders, _unitOfWork, _clock)
            .HandleAsync(new CreateShipmentCommand(orderId.Value, _clerk.Value), default);

    private Task<Result> ShipAsync(Guid shipmentId, string trackingNumber) =>
        new ShipShipmentHandler(new ShipShipmentValidator(), _shipments, _inventory, _orders, _unitOfWork, _clock)
            .HandleAsync(new ShipShipmentCommand(shipmentId, trackingNumber, _clerk.Value), default);

    private async Task<(OrderInfo Order, Shipment Shipment)> PackedShipmentAsync()
    {
        var order = _orders.AddPaidOrder();
        var shipmentId = (await CreateAsync(order.OrderId)).Value;
        var shipment = _shipments.Shipments.Single(s => s.Id.Value == shipmentId);
        shipment.StartPicking();
        shipment.MarkPacked();
        return (order, shipment);
    }
}
