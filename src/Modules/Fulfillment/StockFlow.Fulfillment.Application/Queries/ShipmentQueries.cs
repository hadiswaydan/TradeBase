using StockFlow.Fulfillment.Application.Abstractions;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.Application.Queries;

/// <summary>Lists return at most this many rows. There is no paging yet (known gap).</summary>
public static class FulfillmentQueryLimits
{
    public const int MaxRows = 100;
}

/// <summary>A paid order waiting for the warehouse, with what to pick.</summary>
public sealed record OrderAwaitingShipment(
    Guid OrderId,
    Guid WarehouseId,
    IReadOnlyList<ShipmentItemDetails> Lines);

/// <summary>
/// The warehouse's work queue: Confirmed orders, oldest first. Orders owns order status, so
/// the list comes from Orders through its contract (FU2).
/// </summary>
public sealed class ListOrdersAwaitingShipmentHandler(IOrderService orders)
{
    public async Task<IReadOnlyList<OrderAwaitingShipment>> HandleAsync(Guid? warehouseId, CancellationToken cancellationToken)
    {
        WarehouseId? warehouse = null;
        if (warehouseId is not null && warehouseId != Guid.Empty)
        {
            warehouse = new WarehouseId(warehouseId.Value);
        }

        var waiting = await orders.ListOrdersAwaitingShipmentAsync(warehouse, FulfillmentQueryLimits.MaxRows, cancellationToken);

        var result = new List<OrderAwaitingShipment>();
        foreach (var order in waiting)
        {
            var lines = new List<ShipmentItemDetails>();
            foreach (var line in order.Lines)
            {
                lines.Add(new ShipmentItemDetails(line.OrderItemId, line.ProductId.Value, line.Quantity));
            }

            result.Add(new OrderAwaitingShipment(order.OrderId.Value, order.WarehouseId.Value, lines));
        }

        return result;
    }
}

/// <summary>Staff: any shipment, with its items.</summary>
public sealed class GetShipmentHandler(IShipmentsReadStore readStore)
{
    public async Task<Result<ShipmentDetails>> HandleAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        var shipment = await readStore.GetAsync(shipmentId, cancellationToken);
        if (shipment is null)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(shipmentId);
        }

        return shipment;
    }
}

/// <summary>
/// Staff: shipments, oldest first, optionally only one status and one warehouse. An unknown
/// status is a validation error rather than an empty list, so a typo doesn't look like "no work".
/// </summary>
public sealed class ListShipmentsHandler(IShipmentsReadStore readStore)
{
    public async Task<Result<IReadOnlyList<ShipmentDetails>>> HandleAsync(
        string? status,
        Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        string? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ShipmentStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return Error.Validation("Fulfillment.UnknownStatus", $"'{status}' is not a shipment status.");
            }

            statusFilter = parsed.ToString();
        }

        var shipments = await readStore.ListAsync(statusFilter, warehouseId, FulfillmentQueryLimits.MaxRows, cancellationToken);
        return Result<IReadOnlyList<ShipmentDetails>>.Success(shipments);
    }
}

/// <summary>
/// Customer: the shipment of one of their own orders. Someone else's looks like it doesn't
/// exist (O8).
/// </summary>
public sealed class GetOrderShipmentHandler(IShipmentsReadStore readStore)
{
    public async Task<Result<ShipmentDetails>> HandleAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        var shipment = await readStore.GetByOrderIdAsync(orderId, cancellationToken);
        if (shipment is null || shipment.CustomerId != customerId)
        {
            return FulfillmentApplicationErrors.OrderHasNoShipment(orderId);
        }

        return shipment;
    }
}
