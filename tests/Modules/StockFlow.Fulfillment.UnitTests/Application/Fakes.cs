using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Fulfillment.Application.Abstractions;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.UnitTests.Application;

// In-memory stand-ins, as in the other modules' tests. Orders and Inventory are faked through
// their contracts, exactly as Fulfillment sees them.

internal sealed class FakeShipmentRepository : IShipmentRepository
{
    public List<Shipment> Shipments { get; } = [];

    public Task<Shipment?> GetByIdAsync(ShipmentId shipmentId, CancellationToken cancellationToken) =>
        Task.FromResult(Shipments.FirstOrDefault(shipment => shipment.Id == shipmentId));

    public Task<bool> ExistsForOrderAsync(OrderId orderId, CancellationToken cancellationToken) =>
        Task.FromResult(Shipments.Any(shipment => shipment.OrderId == orderId));

    public void Add(Shipment shipment) => Shipments.Add(shipment);
}

/// <summary>Orders as Fulfillment sees it: order info, and the three fulfillment steps.</summary>
internal sealed class FakeOrderService : IOrderService
{
    private readonly Dictionary<OrderId, OrderInfo> _orders = [];

    /// <summary>Adds a Confirmed (paid) order with the given lines and returns it.</summary>
    public OrderInfo AddPaidOrder(params OrderLineInfo[] lines)
    {
        if (lines.Length == 0)
        {
            lines = [new OrderLineInfo(Guid.NewGuid(), ProductId.New(), 2)];
        }

        var order = new OrderInfo(
            OrderId.New(),
            CustomerId.New(),
            WarehouseId.New(),
            OrderState.Confirmed,
            new Money(10m, new Currency("EUR")),
            TestData.Now.AddMinutes(-5),
            lines);
        _orders[order.OrderId] = order;
        return order;
    }

    public void SetState(OrderId orderId, OrderState state) => _orders[orderId] = _orders[orderId] with { State = state };

    public OrderState StateOf(OrderId orderId) => _orders[orderId].State;

    /// <summary>Who Fulfillment said did each status change, in order.</summary>
    public List<UserId> Actors { get; } = [];

    public Task<OrderInfo?> GetOrderAsync(OrderId orderId, CancellationToken cancellationToken) =>
        Task.FromResult(_orders.GetValueOrDefault(orderId));

    public Task<IReadOnlyList<OrderInfo>> ListOrdersAwaitingShipmentAsync(
        WarehouseId? warehouseId,
        int max,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OrderInfo>>(_orders.Values
            .Where(order => order.State == OrderState.Confirmed && (warehouseId is null || order.WarehouseId == warehouseId))
            .Take(max)
            .ToList());

    public Task<Result> StartProcessingAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        Task.FromResult(Advance(orderId, OrderState.Confirmed, OrderState.Processing, performedBy));

    public Task<Result> MarkShippedAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        Task.FromResult(Advance(orderId, OrderState.Processing, OrderState.Shipped, performedBy));

    public Task<Result> MarkDeliveredAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        Task.FromResult(Advance(orderId, OrderState.Shipped, OrderState.Delivered, performedBy));

    public Task<Result> ConfirmPaymentAsync(OrderId orderId, UserId paidBy, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Fulfillment never calls this.");

    // Same rule as Order.Advance: one allowed previous state, and a repeat is a no-op.
    private Result Advance(OrderId orderId, OrderState from, OrderState to, UserId performedBy)
    {
        Actors.Add(performedBy);
        var order = _orders[orderId];
        if (order.State == to)
        {
            return Result.Success();
        }

        if (order.State != from)
        {
            return Error.Conflict("Orders.InvalidStatusTransition", $"An order cannot go from {order.State} to {to}.");
        }

        _orders[orderId] = order with { State = to };
        return Result.Success();
    }
}

/// <summary>Inventory as Fulfillment sees it: only consuming a reservation.</summary>
internal sealed class FakeInventoryService : IInventoryService
{
    public List<OrderId> Consumed { get; } = [];

    public List<UserId> ShippedBy { get; } = [];

    /// <summary>Makes ConsumeReservation fail, as Inventory would for an already-released reservation.</summary>
    public Error? ConsumeFails { get; set; }

    public Task<Result> ConsumeReservationAsync(OrderId orderId, UserId shippedBy, CancellationToken cancellationToken)
    {
        if (ConsumeFails is { } error)
        {
            return Task.FromResult(Result.Failure(error));
        }

        Consumed.Add(orderId);
        ShippedBy.Add(shippedBy);
        return Task.FromResult(Result.Success());
    }

    public Task<IReadOnlyList<WarehouseAvailability>> GetAvailabilityAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException("Fulfillment never calls this.");

    public Task<Result> ReserveStockAsync(
        OrderId orderId,
        WarehouseId warehouseId,
        IReadOnlyCollection<StockLine> lines,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException("Fulfillment never calls this.");

    public Task<Result> ReleaseReservationAsync(OrderId orderId, StockReleaseReason reason, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Fulfillment never calls this.");
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    public Exception? FailWith { get; set; }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Commits++;
        return Task.CompletedTask;
    }
}

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = TestData.Now;

    public override DateTimeOffset GetUtcNow() => Now;
}
