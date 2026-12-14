namespace StockFlow.Orders.Application;

/// <summary>
/// Names of the database constraints use cases react to. Infrastructure gives the indexes these
/// names; use cases compare against them when a commit fails (D6).
/// </summary>
public static class OrdersConstraints
{
    /// <summary>One order per quote: two "accept" clicks can't both become orders.</summary>
    public const string OrderPerQuoteIndex = "IX_Orders_QuoteId";
}
