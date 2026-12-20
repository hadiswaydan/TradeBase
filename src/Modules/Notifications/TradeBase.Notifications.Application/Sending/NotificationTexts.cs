using System.Globalization;
using TradeBase.Fulfillment.Contracts.IntegrationEvents;
using TradeBase.Orders.Contracts.IntegrationEvents;
using TradeBase.Payments.Contracts.IntegrationEvents;

namespace TradeBase.Notifications.Application.Sending;

/// <summary>A subject line and a plain-text body.</summary>
public sealed record EmailText(string Subject, string Body);

/// <summary>
/// Every email TradeBase sends, in one place (N5). Plain text, written when the event is handled,
/// from the event's own values: nothing is looked up later, so the email describes the moment.
/// </summary>
public static class NotificationTexts
{
    public static EmailText OrderPlaced(string companyName, OrderPlacedIntegrationEvent placed)
    {
        ArgumentNullException.ThrowIfNull(placed);

        var body = $"""
            Hello {companyName},

            We received your order {placed.OrderId}, total {Amount(placed.Total, placed.Currency)}.

            The stock is reserved for you until you pay. If the order isn't paid in time, it
            expires and the stock is released.

            TradeBase
            """;
        return new EmailText("We received your order", body);
    }

    public static EmailText PaymentReceived(string companyName, PaymentSucceededIntegrationEvent paid)
    {
        ArgumentNullException.ThrowIfNull(paid);

        var body = $"""
            Hello {companyName},

            We received your payment of {Amount(paid.Amount, paid.Currency)} for order {paid.OrderId}.
            Your order is confirmed, and we will let you know when it ships.

            TradeBase
            """;
        return new EmailText("Payment received", body);
    }

    public static EmailText OrderShipped(string companyName, ShipmentShippedIntegrationEvent shipped)
    {
        ArgumentNullException.ThrowIfNull(shipped);

        var body = $"""
            Hello {companyName},

            Your order {shipped.OrderId} is on its way.
            Tracking number: {shipped.TrackingNumber}

            TradeBase
            """;
        return new EmailText("Your order has shipped", body);
    }

    /// <summary>"300.00 EUR", the same in every culture.</summary>
    private static string Amount(decimal amount, string currency) =>
        $"{amount.ToString("0.00", CultureInfo.InvariantCulture)} {currency}";
}
