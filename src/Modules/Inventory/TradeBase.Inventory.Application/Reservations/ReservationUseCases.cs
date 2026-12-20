using FluentValidation;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Inventory.Application.Abstractions;
using TradeBase.Inventory.Application.Stock;
using TradeBase.Inventory.Contracts;
using TradeBase.Inventory.Domain.Common;
using TradeBase.Inventory.Domain.Movements;
using TradeBase.Inventory.Domain.Reservations;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Inventory.Application.Reservations;

// The three reservation use cases are called by other modules through IInventoryService, never
// by the API directly. Unlike every other Inventory use case they DON'T commit: they stage their
// changes, and the calling module's use case commits once for both modules (F5). That is how
// "create the order and reserve its stock" becomes one atomic step.

public sealed record ReserveStockCommand(
    OrderId OrderId,
    WarehouseId WarehouseId,
    IReadOnlyList<StockLine> Lines,
    DateTimeOffset ExpiresAt);

public sealed class ReserveStockValidator : AbstractValidator<ReserveStockCommand>
{
    public ReserveStockValidator()
    {
        RuleFor(command => command.OrderId).NotNull();
        RuleFor(command => command.WarehouseId).NotNull();
        RuleFor(command => command.Lines)
            .NotEmpty()
            .Must(lines => lines.Select(line => line.ProductId).Distinct().Count() == lines.Count)
            .WithMessage("Each product can appear only once.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.ProductId).NotNull();
            line.RuleFor(item => item.Quantity).GreaterThan(0);
        });
    }
}

/// <summary>
/// Reserves an order's exact quantities in one warehouse, all or nothing. Two aggregates change
/// together: each balance's Reserved goes up, and a reservation records what was promised.
/// </summary>
public sealed class ReserveStockHandler(
    IValidator<ReserveStockCommand> validator,
    IWarehouseRepository warehouses,
    IInventoryBalanceRepository balances,
    IReservationRepository reservations,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(ReserveStockCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        // The deadline is Orders' (D3); here it is only checked for sense.
        var now = clock.GetUtcNow();
        if (command.ExpiresAt <= now)
        {
            return Error.Validation(ValidationExtensions.ValidationFailedCode, "The reservation must expire in the future.");
        }

        var warehouse = await warehouses.GetByIdAsync(command.WarehouseId, cancellationToken);
        if (warehouse is null)
        {
            return InventoryApplicationErrors.WarehouseNotFound(command.WarehouseId.Value);
        }

        if (!warehouse.IsActive)
        {
            return InventoryApplicationErrors.WarehouseInactive(command.WarehouseId.Value);
        }

        // One reservation per order. A double-clicked "accept" that slips past this check is
        // stopped by the unique index when the caller commits.
        if (await reservations.GetByOrderIdAsync(command.OrderId, cancellationToken) is not null)
        {
            return InventoryApplicationErrors.ReservationAlreadyExists(command.OrderId);
        }

        // Check every line first: Inventory never quietly reserves less than asked.
        var productIds = command.Lines.Select(line => line.ProductId);
        var stock = await Balances.LoadAsync(balances, command.WarehouseId, productIds, cancellationToken);
        var shortages = Balances.FindShortages(stock, command.Lines);
        if (shortages.Count > 0)
        {
            return InventoryApplicationErrors.InsufficientStock(command.WarehouseId, shortages);
        }

        var items = command.Lines.Select(line => new ReservationItem(line.ProductId, new Quantity(line.Quantity))).ToList();
        foreach (var item in items)
        {
            var reserved = stock[item.ProductId].Reserve(item.Quantity);
            if (reserved.IsFailure)
            {
                // Can't happen after the shortage check, unless that check and Reserve disagree.
                throw new InvalidOperationException($"Reserve failed after the shortage check passed: {reserved.Error.Message}");
            }
        }

        reservations.Add(InventoryReservation.Create(command.OrderId, command.WarehouseId, items, command.ExpiresAt, now));
        return Result.Success();
    }
}

/// <summary>
/// Gives an order's reserved stock back, because the order was cancelled or expired. Safe to
/// call twice: the second call changes nothing and still succeeds.
/// </summary>
public sealed class ReleaseReservationHandler(
    IReservationRepository reservations,
    IInventoryBalanceRepository balances,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(OrderId orderId, StockReleaseReason reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderId);

        var reservation = await reservations.GetByOrderIdAsync(orderId, cancellationToken);
        if (reservation is null)
        {
            return InventoryApplicationErrors.ReservationNotFound(orderId);
        }

        var outcome = reservation.Release(ToDomain(reason), clock.GetUtcNow());
        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        // Already released earlier: the balances were given back then. Doing it again would
        // release the same units twice.
        if (outcome.Value == ReleaseOutcome.AlreadyReleased)
        {
            return Result.Success();
        }

        var stock = await Balances.LoadAsync(
            balances,
            reservation.WarehouseId,
            reservation.Items.Select(item => item.ProductId),
            cancellationToken);
        foreach (var item in reservation.Items)
        {
            stock.Require(item.ProductId).Release(item.Quantity);
        }

        return Result.Success();
    }

    // The contract has its own enum so other modules never reference Inventory.Domain.
    private static ReleaseReason ToDomain(StockReleaseReason reason) => reason switch
    {
        StockReleaseReason.Cancelled => ReleaseReason.Cancelled,
        StockReleaseReason.Expired => ReleaseReason.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown release reason."),
    };
}

/// <summary>
/// The order ships: reserved units leave the warehouse. Each balance loses the units from both
/// Reserved and OnHand, and records a Shipment movement pointing to the order.
/// </summary>
public sealed class ConsumeReservationHandler(
    IReservationRepository reservations,
    IInventoryBalanceRepository balances,
    IMovementRepository movements,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(OrderId orderId, UserId shippedBy, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderId);
        ArgumentNullException.ThrowIfNull(shippedBy);

        var reservation = await reservations.GetByOrderIdAsync(orderId, cancellationToken);
        if (reservation is null)
        {
            return InventoryApplicationErrors.ReservationNotFound(orderId);
        }

        var now = clock.GetUtcNow();
        var consumed = reservation.Consume(now);
        if (consumed.IsFailure)
        {
            return consumed.Error;
        }

        var stock = await Balances.LoadAsync(
            balances,
            reservation.WarehouseId,
            reservation.Items.Select(item => item.ProductId),
            cancellationToken);
        var reference = MovementReference.ForOrder(orderId);
        foreach (var item in reservation.Items)
        {
            movements.Add(stock.Require(item.ProductId).Ship(item.Quantity, reference, shippedBy, now));
        }

        return Result.Success();
    }
}
