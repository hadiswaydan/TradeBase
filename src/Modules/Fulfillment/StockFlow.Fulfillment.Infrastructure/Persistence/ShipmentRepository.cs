using Microsoft.EntityFrameworkCore;
using StockFlow.Fulfillment.Application.Abstractions;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Fulfillment.Infrastructure.Persistence;

// Items are owned, so EF loads them with the shipment; no Include needed.
internal sealed class ShipmentRepository(FulfillmentDbContext db) : IShipmentRepository
{
    public Task<Shipment?> GetByIdAsync(ShipmentId shipmentId, CancellationToken cancellationToken) =>
        db.Shipments.FirstOrDefaultAsync(shipment => shipment.Id == shipmentId, cancellationToken);

    public Task<bool> ExistsForOrderAsync(OrderId orderId, CancellationToken cancellationToken) =>
        db.Shipments.AnyAsync(shipment => shipment.OrderId == orderId, cancellationToken);

    public void Add(Shipment shipment) => db.Shipments.Add(shipment);
}
