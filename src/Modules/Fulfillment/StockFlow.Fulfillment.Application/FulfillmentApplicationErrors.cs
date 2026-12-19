using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.Application;

/// <summary>Business failures that need something loaded first, so the domain can't return them (F1).</summary>
public static class FulfillmentApplicationErrors
{
    public static Error OrderNotFound(Guid orderId) =>
        Error.NotFound("Fulfillment.OrderNotFound", $"Order {orderId} does not exist.");

    public static Error ShipmentNotFound(Guid shipmentId) =>
        Error.NotFound("Fulfillment.ShipmentNotFound", $"Shipment {shipmentId} does not exist.");

    public static Error OrderHasNoShipment(Guid orderId) =>
        Error.NotFound("Fulfillment.ShipmentNotFound", $"Order {orderId} has no shipment yet.");

    /// <summary>Only a paid order that no shipment has started can be shipped (spec 1.6.1).</summary>
    public static Error OrderNotReadyToShip(OrderState state) =>
        Error.BusinessRule("Fulfillment.OrderNotReadyToShip", $"An order that is {state} can't be shipped; it must be Confirmed.");

    public static Error ShipmentAlreadyExists(Guid orderId) =>
        Error.Conflict("Fulfillment.ShipmentAlreadyExists", $"Order {orderId} already has a shipment.");
}

/// <summary>Database index names the use cases react to. Must match ShipmentConfiguration.</summary>
public static class FulfillmentConstraints
{
    public const string ShipmentPerOrderIndex = "IX_Shipments_OrderId";
}
