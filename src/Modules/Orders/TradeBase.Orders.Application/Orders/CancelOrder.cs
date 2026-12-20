using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.Inventory.Contracts;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Domain.Orders;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Application.Orders;

/// <param name="CustomerId">The customer account, from the token: whose orders may be cancelled.</param>
/// <param name="UserId">The signed-in user, from the token: recorded in the order's history.</param>
public sealed record CancelOrderCommand(Guid OrderId, Guid CustomerId, Guid UserId);

/// <summary>
/// The customer cancels an unpaid order (spec 1.5). One transaction: the order becomes
/// Cancelled and Inventory releases its reservation (spec section 5). Cancelling twice
/// succeeds and releases nothing the second time.
/// </summary>
public sealed class CancelOrderHandler(
    IOrderRepository orders,
    IInventoryService inventory,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.OrderId == Guid.Empty)
        {
            return OrdersApplicationErrors.OrderNotFound(command.OrderId);
        }

        var order = await orders.GetByIdAsync(new OrderId(command.OrderId), cancellationToken);
        if (order is null || order.CustomerId.Value != command.CustomerId)
        {
            return OrdersApplicationErrors.OrderNotFound(command.OrderId);
        }

        var outcome = order.Cancel(clock.GetUtcNow(), new UserId(command.UserId));
        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        if (outcome.Value == CancelOutcome.AlreadyCancelled)
        {
            return Result.Success();
        }

        var released = await inventory.ReleaseReservationAsync(order.Id, StockReleaseReason.Cancelled, cancellationToken);
        if (released.IsFailure)
        {
            // Nothing is committed, so the order stays PendingPayment. A pending order's
            // reservation can't have shipped, so reaching this means the data is inconsistent.
            return released.Error;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
