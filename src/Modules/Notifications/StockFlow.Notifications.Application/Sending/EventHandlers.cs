using StockFlow.BuildingBlocks.Application.IntegrationEvents;
using StockFlow.Fulfillment.Contracts.IntegrationEvents;
using StockFlow.Notifications.Domain.Notifications;
using StockFlow.Orders.Contracts.IntegrationEvents;
using StockFlow.Payments.Contracts.IntegrationEvents;

namespace StockFlow.Notifications.Application.Sending;

// One handler per event Notifications reacts to. The Worker's outbox dispatcher calls them after
// the event's commit, and commits what they record (OB3). Each one: find the customer, choose the
// words, send.

/// <summary>Orders placed an order: tell the customer it's reserved and waiting for payment.</summary>
public sealed class OrderPlacedHandler(CustomerNotifier notifier)
    : IIntegrationEventHandler<OrderPlacedIntegrationEvent>
{
    public async Task HandleAsync(OrderPlacedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var contact = await notifier.FindContactAsync(integrationEvent.CustomerId, cancellationToken);
        var text = NotificationTexts.OrderPlaced(contact.CompanyName, integrationEvent);
        await notifier.SendAsync(
            contact,
            NotificationKind.OrderPlaced,
            aboutId: integrationEvent.OrderId,
            orderId: integrationEvent.OrderId,
            text,
            cancellationToken);
    }
}

/// <summary>Payments took the money: tell the customer the order is confirmed.</summary>
public sealed class PaymentSucceededHandler(CustomerNotifier notifier)
    : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
{
    public async Task HandleAsync(PaymentSucceededIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var contact = await notifier.FindContactAsync(integrationEvent.CustomerId, cancellationToken);
        var text = NotificationTexts.PaymentReceived(contact.CompanyName, integrationEvent);
        await notifier.SendAsync(
            contact,
            NotificationKind.PaymentReceived,
            aboutId: integrationEvent.PaymentId,
            orderId: integrationEvent.OrderId,
            text,
            cancellationToken);
    }
}

/// <summary>Fulfillment shipped the parcel: give the customer the tracking number.</summary>
public sealed class ShipmentShippedHandler(CustomerNotifier notifier)
    : IIntegrationEventHandler<ShipmentShippedIntegrationEvent>
{
    public async Task HandleAsync(ShipmentShippedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var contact = await notifier.FindContactAsync(integrationEvent.CustomerId, cancellationToken);
        var text = NotificationTexts.OrderShipped(contact.CompanyName, integrationEvent);
        await notifier.SendAsync(
            contact,
            NotificationKind.OrderShipped,
            aboutId: integrationEvent.ShipmentId,
            orderId: integrationEvent.OrderId,
            text,
            cancellationToken);
    }
}
