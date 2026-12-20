using TradeBase.Orders.Domain.Common;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Application;

/// <summary>
/// Failures that need data no single aggregate can see. Failures one aggregate can detect live
/// in the domain's <see cref="OrdersErrors"/>.
/// </summary>
public static class OrdersApplicationErrors
{
    /// <summary>
    /// Also returned when the quote exists but belongs to another customer: a customer must not
    /// learn that someone else's quote exists.
    /// </summary>
    public static Error QuoteNotFound(Guid quoteId) =>
        Error.NotFound("Orders.QuoteNotFound", $"Quote {quoteId} does not exist.");

    /// <summary>Also returned for another customer's order, for the same reason.</summary>
    public static Error OrderNotFound(Guid orderId) =>
        Error.NotFound("Orders.OrderNotFound", $"Order {orderId} does not exist.");

    public static Error ProductsNotFound(IEnumerable<ProductId> productIds) =>
        Error.NotFound("Orders.ProductNotFound", $"Unknown products: {string.Join(", ", productIds)}.");
}
