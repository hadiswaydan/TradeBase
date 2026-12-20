using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.Inventory.Contracts;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Domain.Orders;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Application.Orders;

/// <summary>
/// The payment deadline passed (D3). One transaction: the order becomes Expired and Inventory
/// releases its reservation (spec section 5). Run by the Worker, one order per scope.
/// </summary>
/// <remarks>
/// Returns <c>true</c> if it expired the order, <c>false</c> if there was nothing to do. "Nothing
/// to do" is the normal outcome when payment or cancellation got there first: the Worker's list
/// of overdue orders was read a moment earlier and may be stale. If payment commits between our
/// load and our commit, the order's row version makes our commit fail; the retry then sees
/// Confirmed and returns false.
/// </remarks>
public sealed class ExpireOrderHandler(
    IOrderRepository orders,
    IInventoryService inventory,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty)
        {
            return OrdersApplicationErrors.OrderNotFound(orderId);
        }

        var order = await orders.GetByIdAsync(new OrderId(orderId), cancellationToken);
        if (order is null)
        {
            return OrdersApplicationErrors.OrderNotFound(orderId);
        }

        if (order.Status != OrderStatus.PendingPayment)
        {
            return false;
        }

        var expired = order.Expire(clock.GetUtcNow());
        if (expired.IsFailure)
        {
            return expired.Error;
        }

        var released = await inventory.ReleaseReservationAsync(order.Id, StockReleaseReason.Expired, cancellationToken);
        if (released.IsFailure)
        {
            return released.Error;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return true;
    }
}
