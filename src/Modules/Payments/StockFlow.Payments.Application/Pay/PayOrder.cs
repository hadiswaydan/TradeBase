using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Orders.Contracts;
using StockFlow.Payments.Application.Abstractions;
using StockFlow.Payments.Domain.Payments;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Payments.Application.Pay;

/// <param name="CustomerId">From the signed-in user's token (A4); never from the request body.</param>
/// <param name="IdempotencyKey">Same key for a resent request, a new one for a new try (D5).</param>
/// <param name="PaymentToken">Stands for the customer's card; see <see cref="ChargeRequest"/>.</param>
/// <param name="CustomerId">The customer account, from the token: whose orders may be paid.</param>
/// <param name="UserId">The signed-in user, from the token: recorded in the order's history as who paid.</param>
public sealed record PayOrderCommand(Guid OrderId, Guid CustomerId, Guid UserId, string IdempotencyKey, string PaymentToken);

/// <summary>What happened to one attempt. A declined card is a normal answer here, not an error (P4).</summary>
public sealed record PaymentAttemptResult(
    Guid PaymentId,
    Guid AttemptId,
    Guid OrderId,
    string Status,
    string? FailureReason,
    DateTimeOffset AttemptedAt)
{
    public bool Succeeded => Status == nameof(PaymentAttemptStatus.Succeeded);

    public static PaymentAttemptResult From(Payment payment, PaymentAttempt attempt) =>
        new(payment.Id.Value, attempt.Id.Value, payment.OrderId.Value, attempt.Status.ToString(), attempt.FailureReason, attempt.CreatedAt);
}

public sealed class PayOrderValidator : AbstractValidator<PayOrderCommand>
{
    public const int PaymentTokenMaxLength = 200;

    public PayOrderValidator()
    {
        RuleFor(command => command.OrderId).NotEmpty();
        RuleFor(command => command.CustomerId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.IdempotencyKey)
            .Must(IdempotencyKey.IsValid)
            .WithMessage($"An idempotency key of 1-{IdempotencyKey.MaxLength} characters is required.");
        RuleFor(command => command.PaymentToken).NotEmpty().MaximumLength(PaymentTokenMaxLength);
    }
}

/// <summary>
/// The customer pays an order (spec 1.4). One transaction: the attempt is recorded and, if it
/// succeeded, the order is confirmed (spec section 5).
/// </summary>
/// <remarks>
/// <para>
/// <b>Never twice.</b> A resent request (same key) gets the stored answer and charges nothing
/// (spec 1.4.8). Two copies arriving at the same moment both pass step 1, but the unique index on
/// the key lets only one commit; the other is retried by the <c>UseCaseRunner</c> and then
/// finds the stored answer in step 1.
/// </para>
/// <para>
/// <b>Payment versus expiration.</b> If the Worker expires the order between step 4 and the
/// commit, the order's row version makes our commit fail. The retry sees an expired order and
/// refuses (D3).
/// </para>
/// </remarks>
public sealed class PayOrderHandler(
    IValidator<PayOrderCommand> validator,
    IPaymentRepository payments,
    IOrderService orders,
    IPaymentGateway gateway,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<PaymentAttemptResult>> HandleAsync(PayOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var key = new IdempotencyKey(command.IdempotencyKey);
        var orderId = new OrderId(command.OrderId);
        var now = clock.GetUtcNow();

        // 1. The same request again (a timeout, a double click): answer what happened the first time.
        var earlier = await payments.GetByAttemptKeyAsync(key, cancellationToken);
        if (earlier is not null)
        {
            if (earlier.OrderId != orderId || earlier.CustomerId.Value != command.CustomerId)
            {
                return PaymentsApplicationErrors.IdempotencyKeyReused;
            }

            var attempt = earlier.FindAttempt(key)!;
            return PaymentAttemptResult.From(earlier, attempt);
        }

        // 2. The order, as Orders sees it. Someone else's order looks like it doesn't exist (O8).
        var order = await orders.GetOrderAsync(orderId, cancellationToken);
        if (order is null || order.CustomerId.Value != command.CustomerId)
        {
            return PaymentsApplicationErrors.OrderNotFound(command.OrderId);
        }

        // 3. One payment per order, started by the first attempt. Once paid, never again (D5).
        var payment = await payments.GetByOrderIdAsync(orderId, cancellationToken);
        if (payment is null)
        {
            payment = Payment.Start(order.OrderId, order.CustomerId, order.Total, now);
            payments.Add(payment);
        }

        var allowed = payment.CheckNewAttemptAllowed();
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        // 4. Never charge for an order that can't be confirmed any more. Orders checks this
        //    again in step 6; checking here first means a late customer isn't charged at all.
        if (order.State != OrderState.PendingPayment)
        {
            return PaymentsApplicationErrors.OrderNotPayable(order.State);
        }

        if (now > order.PaymentDeadline)
        {
            return PaymentsApplicationErrors.PaymentDeadlinePassed;
        }

        // 5. Ask the provider. The key goes along, so the provider can't charge twice either.
        var charge = await gateway.ChargeAsync(new ChargeRequest(key.Value, payment.Amount, command.PaymentToken), cancellationToken);

        // 6. Record the answer. A success also confirms the order, in the same commit.
        PaymentAttempt recorded;
        if (charge.Succeeded)
        {
            recorded = payment.RecordSucceededAttempt(key, now);

            var confirmed = await orders.ConfirmPaymentAsync(orderId, new UserId(command.UserId), cancellationToken);
            if (confirmed.IsFailure)
            {
                // Nothing is committed. Only possible if the deadline passed during the last few
                // milliseconds; with a real provider the charge would need refunding (known gap).
                return confirmed.Error;
            }
        }
        else
        {
            // The order stays PendingPayment and keeps its stock: the customer may try again
            // with a new key until the deadline (spec 1.4.5).
            recorded = payment.RecordFailedAttempt(key, charge.FailureReason ?? "The payment was declined.", now);
        }

        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName is PaymentsConstraints.AttemptKeyIndex
                or PaymentsConstraints.PaymentPerOrderIndex
                or PaymentsConstraints.OneSucceededAttemptIndex)
        {
            // Another request for this order was saved first. Retrying in a fresh scope sees what
            // it saved: the stored attempt (same key), the existing payment, or "already paid".
            throw new ConcurrencyConflictException("Another payment request for this order was saved first.", exception);
        }

        return PaymentAttemptResult.From(payment, recorded);
    }
}
