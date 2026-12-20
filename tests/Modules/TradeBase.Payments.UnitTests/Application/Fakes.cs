using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.Orders.Contracts;
using TradeBase.Payments.Application.Abstractions;
using TradeBase.Payments.Domain.Payments;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Payments.UnitTests.Application;

// In-memory stand-ins, as in the other modules' tests. Orders is faked through its contract,
// exactly as Payments sees it.

internal sealed class FakePaymentRepository : IPaymentRepository
{
    public List<Payment> Payments { get; } = [];

    public Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken) =>
        Task.FromResult(Payments.FirstOrDefault(payment => payment.OrderId == orderId));

    public Task<Payment?> GetByAttemptKeyAsync(IdempotencyKey key, CancellationToken cancellationToken) =>
        Task.FromResult(Payments.FirstOrDefault(payment => payment.FindAttempt(key) is not null));

    public void Add(Payment payment) => Payments.Add(payment);
}

/// <summary>Orders through its contract. <see cref="Add"/> an order to make it exist.</summary>
internal sealed class FakeOrderService : IOrderService
{
    private readonly Dictionary<OrderId, OrderInfo> _orders = [];

    public List<OrderId> Confirmed { get; } = [];

    /// <summary>Who Payments said paid, for each confirmation.</summary>
    public List<UserId> PaidBy { get; } = [];

    /// <summary>Makes ConfirmPayment fail, as if the deadline passed a moment ago (D3).</summary>
    public Error? ConfirmFails { get; set; }

    public void Add(OrderInfo order) => _orders[order.OrderId] = order;

    public Task<OrderInfo?> GetOrderAsync(OrderId orderId, CancellationToken cancellationToken) =>
        Task.FromResult(_orders.GetValueOrDefault(orderId));

    public Task<Result> ConfirmPaymentAsync(OrderId orderId, UserId paidBy, CancellationToken cancellationToken)
    {
        if (ConfirmFails is { } error)
        {
            return Task.FromResult(Result.Failure(error));
        }

        Confirmed.Add(orderId);
        PaidBy.Add(paidBy);
        _orders[orderId] = _orders[orderId] with { State = OrderState.Confirmed };
        return Task.FromResult(Result.Success());
    }

    public Task<IReadOnlyList<OrderInfo>> ListOrdersAwaitingShipmentAsync(
        WarehouseId? warehouseId,
        int max,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException("Payments never calls this.");

    public Task<Result> StartProcessingAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Payments never calls this.");

    public Task<Result> MarkShippedAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Payments never calls this.");

    public Task<Result> MarkDeliveredAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Payments never calls this.");
}

/// <summary>A provider that answers whatever <see cref="NextAnswer"/> says, and counts the charges.</summary>
internal sealed class FakePaymentGateway : IPaymentGateway
{
    public ChargeResult NextAnswer { get; set; } = ChargeResult.Success();

    public List<ChargeRequest> Charges { get; } = [];

    public Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken cancellationToken)
    {
        Charges.Add(request);
        return Task.FromResult(NextAnswer);
    }
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    public Exception? FailWith { get; set; }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Commits++;
        return Task.CompletedTask;
    }
}

/// <summary>A clock tests can move forward, for the 15-minute payment deadline (F3).</summary>
internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = TestData.Now;

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan by) => Now += by;
}
