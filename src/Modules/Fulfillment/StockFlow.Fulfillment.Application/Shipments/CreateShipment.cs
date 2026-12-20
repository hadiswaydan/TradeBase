using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Fulfillment.Application.Abstractions;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.Application.Shipments;

/// <param name="UserId">The signed-in employee, from the token: recorded in the order's history.</param>
public sealed record CreateShipmentCommand(Guid OrderId, Guid UserId);

public sealed class CreateShipmentValidator : AbstractValidator<CreateShipmentCommand>
{
    public CreateShipmentValidator()
    {
        RuleFor(command => command.OrderId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
    }
}

/// <summary>
/// The warehouse takes a paid order from its queue: a pending shipment for every order line,
/// and the order moves to Processing (D2). One transaction, so an order is never Processing
/// without a shipment, nor shipped twice.
/// </summary>
public sealed class CreateShipmentHandler(
    IValidator<CreateShipmentCommand> validator,
    IShipmentRepository shipments,
    IOrderService orders,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(CreateShipmentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var orderId = new OrderId(command.OrderId);

        var order = await orders.GetOrderAsync(orderId, cancellationToken);
        if (order is null)
        {
            return FulfillmentApplicationErrors.OrderNotFound(command.OrderId);
        }

        // Checked before the status: an order with a shipment is Processing or later, and
        // "already has a shipment" says more than "isn't Confirmed".
        if (await shipments.ExistsForOrderAsync(orderId, cancellationToken))
        {
            return FulfillmentApplicationErrors.ShipmentAlreadyExists(command.OrderId);
        }

        if (order.State != OrderState.Confirmed)
        {
            return FulfillmentApplicationErrors.OrderNotReadyToShip(order.State);
        }

        // Every line, in full: no partial shipments (spec 1.6.3).
        var items = new List<ShipmentItem>();
        foreach (var line in order.Lines)
        {
            items.Add(new ShipmentItem(line.OrderItemId, line.ProductId, line.Quantity));
        }

        var shipment = Shipment.Create(order.OrderId, order.CustomerId, order.WarehouseId, items, clock.GetUtcNow());
        shipments.Add(shipment);

        var started = await orders.StartProcessingAsync(orderId, new UserId(command.UserId), cancellationToken);
        if (started.IsFailure)
        {
            return started.Error;
        }

        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == FulfillmentConstraints.ShipmentPerOrderIndex)
        {
            // Someone else created this order's shipment a moment ago. The retry, in a fresh
            // scope, finds it and answers ShipmentAlreadyExists.
            throw new ConcurrencyConflictException("Another shipment for this order was saved first.", exception);
        }

        return shipment.Id.Value;
    }
}
