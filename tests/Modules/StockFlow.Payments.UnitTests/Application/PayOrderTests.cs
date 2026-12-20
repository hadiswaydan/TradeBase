using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Orders.Contracts;
using StockFlow.Payments.Application;
using StockFlow.Payments.Application.Abstractions;
using StockFlow.Payments.Application.Pay;
using StockFlow.Payments.Domain;
using StockFlow.Payments.Domain.Payments;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;
using static StockFlow.Payments.UnitTests.TestData;

namespace StockFlow.Payments.UnitTests.Application;

public sealed class PayOrderTests
{
    private readonly FakePaymentRepository _payments = new();
    private readonly FakeOrderService _orders = new();
    private readonly FakePaymentGateway _gateway = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly TestClock _clock = new();
    private readonly CustomerId _customer = CustomerId.New();
    private readonly UserId _user = UserId.New();

    private PayOrderHandler Handler() => new(new PayOrderValidator(), _payments, _orders, _gateway, _unitOfWork, _clock);

    /// <summary>An order waiting for payment: 120 EUR, 15 minutes from now (D3).</summary>
    private OrderId PendingOrder(CustomerId? customer = null, OrderState state = OrderState.PendingPayment)
    {
        var order = new OrderInfo(
            OrderId.New(),
            customer ?? _customer,
            WarehouseId.New(),
            state,
            Eur(120m),
            Now.AddMinutes(15),
            []);
        _orders.Add(order);
        return order.OrderId;
    }

    private Task<Result<PaymentAttemptResult>> PayAsync(OrderId orderId, string key, CustomerId? customer = null) =>
        Handler().HandleAsync(
            new PayOrderCommand(orderId.Value, (customer ?? _customer).Value, _user.Value, key, "any-token"),
            CancellationToken.None);

    [Fact]
    public async Task A_successful_payment_is_recorded_and_confirms_the_order_in_one_commit()
    {
        var orderId = PendingOrder();

        var result = await PayAsync(orderId, "key-1");

        Assert.True(result.Value.Succeeded);
        Assert.Equal([orderId], _orders.Confirmed);
        Assert.Equal([_user], _orders.PaidBy);
        Assert.Equal(1, _unitOfWork.Commits);

        var payment = Assert.Single(_payments.Payments);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(Eur(120m), payment.Amount);
    }

    [Fact]
    public async Task The_provider_is_charged_the_order_total_with_the_clients_key()
    {
        var orderId = PendingOrder();

        await PayAsync(orderId, "key-1");

        var charge = Assert.Single(_gateway.Charges);
        Assert.Equal(Eur(120m), charge.Amount);
        Assert.Equal("key-1", charge.IdempotencyKey);
    }

    [Fact]
    public async Task A_declined_card_is_recorded_and_the_order_stays_pending()
    {
        var orderId = PendingOrder();
        _gateway.NextAnswer = ChargeResult.Declined("The card was declined.");

        var result = await PayAsync(orderId, "key-1");

        // Not an error: the attempt was made and recorded (P4).
        Assert.True(result.IsSuccess);
        Assert.Equal("Failed", result.Value.Status);
        Assert.Equal("The card was declined.", result.Value.FailureReason);
        Assert.Empty(_orders.Confirmed);
        Assert.Equal(1, _unitOfWork.Commits);
    }

    [Fact]
    public async Task After_a_decline_the_customer_can_try_again_with_a_new_key()
    {
        var orderId = PendingOrder();
        _gateway.NextAnswer = ChargeResult.Declined("The card was declined.");
        await PayAsync(orderId, "key-1");

        _gateway.NextAnswer = ChargeResult.Success();
        var retry = await PayAsync(orderId, "key-2");

        Assert.True(retry.Value.Succeeded);
        var payment = Assert.Single(_payments.Payments);
        Assert.Equal(2, payment.Attempts.Count);
    }

    [Fact]
    public async Task The_same_key_again_returns_the_stored_answer_and_charges_nothing()
    {
        var orderId = PendingOrder();
        var first = await PayAsync(orderId, "key-1");

        var again = await PayAsync(orderId, "key-1");

        Assert.Equal(first.Value, again.Value);
        Assert.Single(_gateway.Charges);
        Assert.Equal(1, _unitOfWork.Commits);
    }

    [Fact]
    public async Task A_key_already_used_for_another_order_is_refused()
    {
        await PayAsync(PendingOrder(), "key-1");

        var result = await PayAsync(PendingOrder(), "key-1");

        Assert.Equal(PaymentsApplicationErrors.IdempotencyKeyReused, result.Error);
    }

    [Fact]
    public async Task Once_paid_a_new_attempt_is_refused_before_charging()
    {
        var orderId = PendingOrder();
        await PayAsync(orderId, "key-1");

        var result = await PayAsync(orderId, "key-2");

        Assert.Equal(PaymentsErrors.AlreadyPaid, result.Error);
        Assert.Single(_gateway.Charges);
    }

    [Fact]
    public async Task Another_customers_order_looks_like_it_does_not_exist()
    {
        var orderId = PendingOrder();

        var result = await PayAsync(orderId, "key-1", customer: CustomerId.New());

        Assert.Equal("Payments.OrderNotFound", result.Error.Code);
        Assert.Empty(_gateway.Charges);
    }

    [Theory]
    [InlineData(OrderState.Cancelled)]
    [InlineData(OrderState.Expired)]
    public async Task An_order_that_is_no_longer_waiting_for_payment_is_not_charged(OrderState state)
    {
        var orderId = PendingOrder(state: state);

        var result = await PayAsync(orderId, "key-1");

        Assert.Equal("Payments.OrderNotPayable", result.Error.Code);
        Assert.Empty(_gateway.Charges);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task After_the_deadline_nothing_is_charged_even_before_the_worker_expires_the_order()
    {
        var orderId = PendingOrder();
        _clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

        var result = await PayAsync(orderId, "key-1");

        Assert.Equal(PaymentsApplicationErrors.PaymentDeadlinePassed, result.Error);
        Assert.Empty(_gateway.Charges);
    }

    [Fact]
    public async Task At_exactly_the_deadline_payment_is_still_accepted()
    {
        var orderId = PendingOrder();
        _clock.Advance(TimeSpan.FromMinutes(15));

        var result = await PayAsync(orderId, "key-1");

        Assert.True(result.Value.Succeeded);
    }

    [Fact]
    public async Task A_missing_key_is_a_validation_error()
    {
        var result = await PayAsync(PendingOrder(), "");

        Assert.Equal(ValidationExtensions.ValidationFailedCode, result.Error.Code);
        Assert.Empty(_gateway.Charges);
    }

    [Fact]
    public async Task If_orders_refuses_to_confirm_nothing_is_committed()
    {
        var orderId = PendingOrder();
        var refusal = Error.BusinessRule("Orders.PaymentDeadlinePassed", "Too late.");
        _orders.ConfirmFails = refusal;

        var result = await PayAsync(orderId, "key-1");

        Assert.Equal(refusal, result.Error);
        Assert.Equal(0, _unitOfWork.Commits);
    }

    [Fact]
    public async Task Losing_a_race_on_the_key_index_becomes_a_conflict_the_runner_retries()
    {
        var orderId = PendingOrder();
        _unitOfWork.FailWith = new UniqueConstraintViolationException(PaymentsConstraints.AttemptKeyIndex, new InvalidOperationException());

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => PayAsync(orderId, "key-1"));
    }
}
