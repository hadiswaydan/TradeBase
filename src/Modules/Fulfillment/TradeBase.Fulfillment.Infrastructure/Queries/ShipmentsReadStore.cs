using Microsoft.EntityFrameworkCore;
using TradeBase.Fulfillment.Application.Abstractions;
using TradeBase.Fulfillment.Domain.Shipments;
using TradeBase.Fulfillment.Infrastructure.Persistence;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Fulfillment.Infrastructure.Queries;

/// <summary>No tracking, flat records. Never used to change data.</summary>
internal sealed class ShipmentsReadStore(FulfillmentDbContext db) : IShipmentsReadStore
{
    public async Task<ShipmentDetails?> GetAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        if (shipmentId == Guid.Empty)
        {
            return null;
        }

        var id = new ShipmentId(shipmentId);
        var shipment = await db.Shipments.AsNoTracking().FirstOrDefaultAsync(shipment => shipment.Id == id, cancellationToken);
        if (shipment is null)
        {
            return null;
        }

        return ToDetails(shipment);
    }

    public async Task<ShipmentDetails?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty)
        {
            return null;
        }

        var id = new OrderId(orderId);
        var shipment = await db.Shipments.AsNoTracking().FirstOrDefaultAsync(shipment => shipment.OrderId == id, cancellationToken);
        if (shipment is null)
        {
            return null;
        }

        return ToDetails(shipment);
    }

    public async Task<IReadOnlyList<ShipmentDetails>> ListAsync(
        string? status,
        Guid? warehouseId,
        int max,
        CancellationToken cancellationToken)
    {
        var query = db.Shipments.AsNoTracking();

        if (status is not null)
        {
            var wanted = Enum.Parse<ShipmentStatus>(status);
            query = query.Where(shipment => shipment.Status == wanted);
        }

        if (warehouseId is not null && warehouseId != Guid.Empty)
        {
            var warehouse = new WarehouseId(warehouseId.Value);
            query = query.Where(shipment => shipment.WarehouseId == warehouse);
        }

        var shipments = await query
            .OrderBy(shipment => shipment.CreatedAt)
            .Take(max)
            .ToListAsync(cancellationToken);

        var result = new List<ShipmentDetails>();
        foreach (var shipment in shipments)
        {
            result.Add(ToDetails(shipment));
        }

        return result;
    }

    private static ShipmentDetails ToDetails(Shipment shipment)
    {
        var items = new List<ShipmentItemDetails>();
        foreach (var item in shipment.Items)
        {
            items.Add(new ShipmentItemDetails(item.OrderItemId, item.ProductId.Value, item.Quantity));
        }

        return new ShipmentDetails(
            shipment.Id.Value,
            shipment.OrderId.Value,
            shipment.CustomerId.Value,
            shipment.WarehouseId.Value,
            shipment.Status.ToString(),
            shipment.TrackingNumber?.Value,
            shipment.CreatedAt,
            shipment.ShippedAt,
            shipment.DeliveredAt,
            items);
    }
}
