using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Domain.Common;
using StockFlow.Orders.Domain.Orders;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.Application.Orders;

public sealed record CancelOrderCommand(Guid OrderId, Guid CustomerId);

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

        var outcome = order.Cancel(clock.GetUtcNow(), OrderActors.Customer(order.CustomerId));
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
