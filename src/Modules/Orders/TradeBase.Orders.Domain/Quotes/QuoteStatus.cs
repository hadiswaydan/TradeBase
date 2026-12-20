namespace TradeBase.Orders.Domain.Quotes;

/// <summary>
/// <code>
///         Accept(orderId)
///  Open ─────────────────► Accepted     (terminal: an order exists)
///   │
///   ├──── Reject() ──────► Rejected     (terminal)
///   │
///   └──── Supersede(new) ► Superseded   (terminal: a newer quote replaced it)
/// </code>
/// "Expired" is not a status: an open quote past <see cref="CheckoutQuote.ExpiresAt"/> simply
/// can't be accepted any more. Nothing has to run to expire it (O3).
/// </summary>
public enum QuoteStatus
{
    Open,
    Accepted,
    Rejected,
    Superseded,
}
