using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Fulfillment.Application.Abstractions;

/// <summary>Loads and adds shipments for changing them. Reading for screens goes through <see cref="IShipmentsReadStore"/>.</summary>
public interface IShipmentRepository
{
    /// <summary>The shipment with its items, tracked for changes.</summary>
    Task<Shipment?> GetByIdAsync(ShipmentId shipmentId, CancellationToken cancellationToken);

    Task<bool> ExistsForOrderAsync(OrderId orderId, CancellationToken cancellationToken);

    void Add(Shipment shipment);
}
