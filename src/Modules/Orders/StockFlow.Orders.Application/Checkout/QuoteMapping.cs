using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Domain.Quotes;

namespace StockFlow.Orders.Application.Checkout;

/// <summary>
/// Turns a quote into what the customer is shown. Used by the use cases (for a quote they just
/// made) and by the read store (for a saved one), so both answers look exactly the same.
/// </summary>
public static class QuoteMapping
{
    public static QuoteDetails ToDetails(this CheckoutQuote quote) =>
        new(
            quote.Id.Value,
            quote.CustomerId.Value,
            quote.WarehouseId.Value,
            quote.Status.ToString(),
            quote.CreatedAt,
            quote.ExpiresAt,
            quote.OrderId?.Value,
            quote.SupersededBy?.Value,
            quote.OfferedTotal.Amount,
            quote.OfferedTotal.Currency.Code,
            quote.Lines
                .Select(line => new QuoteLineDetails(
                    line.ProductId.Value,
                    line.Sku,
                    line.ProductName,
                    line.UnitPrice.Amount,
                    line.Requested,
                    line.Offered))
                .ToList());
}
