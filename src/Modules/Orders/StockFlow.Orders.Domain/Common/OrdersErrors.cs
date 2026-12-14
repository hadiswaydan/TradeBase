using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.Domain.Common;

/// <summary>
/// Every expected failure the Orders domain can report (F1). Codes are stable; clients may
/// depend on them.
/// </summary>
public static class OrdersErrors
{
    public static readonly Error NothingAvailable = Error.BusinessRule(
        "Orders.NothingAvailable",
        "None of the requested products are available in any warehouse, so checkout cannot proceed.");

    public static readonly Error QuoteExpired = Error.BusinessRule(
        "Orders.QuoteExpired",
        "The quote has expired. Request a new quote.");

    public static readonly Error QuoteNotOpen = Error.Conflict(
        "Orders.QuoteNotOpen",
        "The quote was already rejected or replaced by a newer quote.");

    public static readonly Error QuoteAlreadyAccepted = Error.Conflict(
        "Orders.QuoteAlreadyAccepted",
        "The quote was already accepted and became an order.");

    public static readonly Error PaymentDeadlinePassed = Error.BusinessRule(
        "Orders.PaymentDeadlinePassed",
        "The payment deadline has passed. The order can no longer be confirmed.");

    public static readonly Error PaymentDeadlineNotReached = Error.BusinessRule(
        "Orders.PaymentDeadlineNotReached",
        "The order's payment deadline has not passed yet, so it cannot expire.");

    public static readonly Error OrderNotPendingPayment = Error.Conflict(
        "Orders.OrderNotPendingPayment",
        "The order is no longer waiting for payment.");

    public static readonly Error OrderAlreadyExpired = Error.Conflict(
        "Orders.OrderAlreadyExpired",
        "The order has expired, so it can no longer be cancelled.");

    public static readonly Error OrderAlreadyPaid = Error.Conflict(
        "Orders.OrderAlreadyPaid",
        "The order has been paid. Paid orders cannot be cancelled through ordinary cancellation.");

    public static Error InvalidTransition(Orders.OrderStatus from, Orders.OrderStatus to) =>
        Error.Conflict("Orders.InvalidStatusTransition", $"An order cannot go from {from} to {to}.");
}
