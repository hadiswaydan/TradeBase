namespace TradeBase.Notifications.Domain.Notifications;

/// <summary>What a notification tells the customer. One per integration event it reacts to.</summary>
public enum NotificationKind
{
    /// <summary>From Orders' <c>OrderPlacedIntegrationEvent</c>. About the order.</summary>
    OrderPlaced,

    /// <summary>From Payments' <c>PaymentSucceededIntegrationEvent</c>. About the payment.</summary>
    PaymentReceived,

    /// <summary>From Fulfillment's <c>ShipmentShippedIntegrationEvent</c>. About the shipment.</summary>
    OrderShipped,
}
