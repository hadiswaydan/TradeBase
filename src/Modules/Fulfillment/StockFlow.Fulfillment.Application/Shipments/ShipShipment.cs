using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Fulfillment.Application.Abstractions;
using StockFlow.Fulfillment.Domain.Shipments;
using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.Application.Shipments;

/// <param name="UserId">The signed-in employee, from the token: recorded on the stock movements and the order's history.</param>
public sealed record ShipShipmentCommand(Guid ShipmentId, string TrackingNumber, Guid UserId);

public sealed class ShipShipmentValidator : AbstractValidator<ShipShipmentCommand>
{
    public ShipShipmentValidator()
    {
        RuleFor(command => command.ShipmentId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.TrackingNumber)
            .Must(TrackingNumber.IsValid)
            .WithMessage($"A tracking number of 1-{TrackingNumber.MaxLength} characters is required.");
    }
}

/// <summary>
/// The parcel goes to the carrier. One transaction for three modules (D2, spec section 5):
/// the shipment becomes Shipped, Inventory consumes the reservation (the units leave Reserved
/// and OnHand), and the order becomes Shipped. Any failure saves none of it.
/// </summary>
public sealed class ShipShipmentHandler(
    IValidator<ShipShipmentCommand> validator,
    IShipmentRepository shipments,
    IInventoryService inventory,
    IOrderService orders,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(ShipShipmentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var shipment = await shipments.GetByIdAsync(new ShipmentId(command.ShipmentId), cancellationToken);
        if (shipment is null)
        {
            return FulfillmentApplicationErrors.ShipmentNotFound(command.ShipmentId);
        }

        // Only a packed shipment ships, and only once. This is what keeps the stock from being
        // consumed twice; two clerks pressing "ship" at once are settled by the row version,
        // and the retry gets this error (FU4).
        var shipped = shipment.Ship(new TrackingNumber(command.TrackingNumber), clock.GetUtcNow());
        if (shipped.IsFailure)
        {
            return shipped.Error;
        }

        var shippedBy = new UserId(command.UserId);
        var consumed = await inventory.ConsumeReservationAsync(shipment.OrderId, shippedBy, cancellationToken);
        if (consumed.IsFailure)
        {
            return consumed.Error;
        }

        var marked = await orders.MarkShippedAsync(shipment.OrderId, shippedBy, cancellationToken);
        if (marked.IsFailure)
        {
            return marked.Error;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
