using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Fulfillment.Application.Abstractions;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.Application.Shipments;

/// <summary>
/// Picking starts. Warehouse detail only: the order doesn't change (D2). Repeating it changes
/// nothing, so a double click is harmless.
/// </summary>
public sealed class StartPickingHandler(IShipmentRepository shipments, IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        if (shipmentId == Guid.Empty)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(shipmentId);
        }

        var shipment = await shipments.GetByIdAsync(new ShipmentId(shipmentId), cancellationToken);
        if (shipment is null)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(shipmentId);
        }

        var started = shipment.StartPicking();
        if (started.IsFailure)
        {
            return started.Error;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Everything is boxed. Warehouse detail only, like picking (D2). Repeatable.</summary>
public sealed class MarkPackedHandler(IShipmentRepository shipments, IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(Guid shipmentId, CancellationToken cancellationToken)
    {
        if (shipmentId == Guid.Empty)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(shipmentId);
        }

        var shipment = await shipments.GetByIdAsync(new ShipmentId(shipmentId), cancellationToken);
        if (shipment is null)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(shipmentId);
        }

        var packed = shipment.MarkPacked();
        if (packed.IsFailure)
        {
            return packed.Error;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>
/// The customer received the parcel: the shipment and the order both become Delivered, in one
/// commit (D2). Recorded separately from shipping (spec 1.6.6). Repeatable.
/// </summary>
public sealed class MarkDeliveredHandler(
    IShipmentRepository shipments,
    IOrderService orders,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <param name="userId">The signed-in employee, from the token: recorded in the order's history.</param>
    public async Task<Result> HandleAsync(Guid shipmentId, Guid userId, CancellationToken cancellationToken)
    {
        if (shipmentId == Guid.Empty)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(shipmentId);
        }

        var shipment = await shipments.GetByIdAsync(new ShipmentId(shipmentId), cancellationToken);
        if (shipment is null)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(shipmentId);
        }

        var delivered = shipment.MarkDelivered(clock.GetUtcNow());
        if (delivered.IsFailure)
        {
            return delivered.Error;
        }

        var marked = await orders.MarkDeliveredAsync(shipment.OrderId, new UserId(userId), cancellationToken);
        if (marked.IsFailure)
        {
            return marked.Error;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
