using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.Domain;

/// <summary>Business failures the Fulfillment domain itself can return (F1).</summary>
public static class FulfillmentErrors
{
    /// <summary>A step out of order, such as shipping before packing. Same kind as Orders' (Conflict).</summary>
    public static Error InvalidTransition(ShipmentStatus from, ShipmentStatus to) =>
        Error.Conflict("Fulfillment.InvalidStatusTransition", $"A shipment cannot go from {from} to {to}.");
}
