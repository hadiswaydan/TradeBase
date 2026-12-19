using StockFlow.Orders.Contracts;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Payments.Application;

/// <summary>Failures found by Payments' use cases, beyond the domain's own (F1).</summary>
public static class PaymentsApplicationErrors
{
    /// <summary>Also returned for another customer's order, so it can't be told apart (O8).</summary>
    public static Error OrderNotFound(Guid orderId) =>
        Error.NotFound("Payments.OrderNotFound", $"Order {orderId} does not exist.");

    public static Error PaymentNotFound(Guid orderId) =>
        Error.NotFound("Payments.PaymentNotFound", $"Order {orderId} has no payment yet.");

    /// <summary>Cancelled, expired, or already further along. Nothing was charged.</summary>
    public static Error OrderNotPayable(OrderState state) =>
        Error.BusinessRule("Payments.OrderNotPayable", $"An order that is {state} can't be paid.");

    /// <summary>The 15 minutes are over (D3), even if the Worker hasn't expired the order yet. Nothing was charged.</summary>
    public static readonly Error PaymentDeadlinePassed =
        Error.BusinessRule("Payments.PaymentDeadlinePassed", "The time to pay this order has run out.");

    /// <summary>The client sent a key it already used for a different order (D5).</summary>
    public static readonly Error IdempotencyKeyReused =
        Error.Conflict("Payments.IdempotencyKeyReused", "This idempotency key was already used for another payment.");
}

/// <summary>Names of the indexes that guarantee D5's rules, so use cases can recognize their violations.</summary>
public static class PaymentsConstraints
{
    public const string PaymentPerOrderIndex = "IX_Payments_OrderId";

    public const string AttemptKeyIndex = "IX_PaymentAttempts_IdempotencyKey";

    public const string OneSucceededAttemptIndex = "IX_PaymentAttempts_OneSucceededPerPayment";
}
