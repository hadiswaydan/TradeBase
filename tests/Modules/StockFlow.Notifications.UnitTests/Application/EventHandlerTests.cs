using StockFlow.Fulfillment.Contracts.IntegrationEvents;
using StockFlow.Identity.Contracts;
using StockFlow.Notifications.Application.Sending;
using StockFlow.Notifications.Domain.Notifications;
using StockFlow.Orders.Contracts.IntegrationEvents;
using StockFlow.Payments.Contracts.IntegrationEvents;
using static StockFlow.Notifications.UnitTests.TestData;

namespace StockFlow.Notifications.UnitTests.Application;

public sealed class EventHandlerTests
{
    private readonly FakeCustomerDirectory _directory = new();
    private readonly FakeEmailSender _email = new();
    private readonly FakeNotificationRepository _notifications = new();
    private readonly Guid _customerId = Guid.NewGuid();
    private readonly Guid _orderId = Guid.NewGuid();

    public EventHandlerTests()
    {
        _directory.Add(new CustomerContact(_customerId, "Acme Tools", ["buyer@acme.test"]));
    }

    private CustomerNotifier Notifier => new(_directory, _email, _notifications, new TestClock());

    private OrderPlacedIntegrationEvent Placed => new(_orderId, _customerId, 300m, "EUR", Now);

    [Fact]
    public async Task An_order_placed_is_emailed_to_the_customer_and_recorded()
    {
        await new OrderPlacedHandler(Notifier).HandleAsync(Placed, CancellationToken.None);

        var email = Assert.Single(_email.Sent);
        Assert.Equal("buyer@acme.test", email.To);
        Assert.Equal("We received your order", email.Subject);
        Assert.Contains("Hello Acme Tools,", email.Body, StringComparison.Ordinal);
        Assert.Contains($"order {_orderId}, total 300.00 EUR", email.Body, StringComparison.Ordinal);

        var notification = Assert.Single(_notifications.Notifications);
        Assert.Equal((NotificationKind.OrderPlaced, _orderId, _orderId), (notification.Kind, notification.AboutId, notification.OrderId.Value));
        Assert.Equal((email.To, email.Subject, email.Body), (notification.Recipient, notification.Subject, notification.Body));
        Assert.Equal(Now, notification.SentAt);
    }

    [Fact]
    public async Task The_same_event_twice_sends_one_email()
    {
        // OB3: the outbox may deliver an event again after a failure.
        var handler = new OrderPlacedHandler(Notifier);

        await handler.HandleAsync(Placed, CancellationToken.None);
        await handler.HandleAsync(Placed, CancellationToken.None);

        Assert.Single(_email.Sent);
        Assert.Single(_notifications.Notifications);
    }

    [Fact]
    public async Task Every_user_of_the_customer_gets_the_email()
    {
        _directory.Add(new CustomerContact(_customerId, "Acme Tools", ["buyer@acme.test", "boss@acme.test"]));

        await new OrderPlacedHandler(Notifier).HandleAsync(Placed, CancellationToken.None);

        Assert.Equal(["buyer@acme.test", "boss@acme.test"], _email.Sent.Select(email => email.To));
        Assert.Equal(2, _notifications.Notifications.Count);
    }

    [Fact]
    public async Task A_customer_Identity_doesnt_know_is_an_error_so_the_outbox_retries()
    {
        var unknown = Placed with { CustomerId = Guid.NewGuid() };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OrderPlacedHandler(Notifier).HandleAsync(unknown, CancellationToken.None));
        Assert.Empty(_notifications.Notifications);
    }

    [Fact]
    public async Task An_email_that_fails_to_send_is_not_recorded()
    {
        // The exception reaches the outbox, which tries again later (OB4).
        _email.Fails = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OrderPlacedHandler(Notifier).HandleAsync(Placed, CancellationToken.None));
        Assert.Empty(_notifications.Notifications);
    }

    [Fact]
    public async Task A_payment_is_emailed_with_its_amount_and_recorded_against_the_payment()
    {
        var paymentId = Guid.NewGuid();
        var paid = new PaymentSucceededIntegrationEvent(paymentId, _orderId, _customerId, 300m, "EUR", Now);

        await new PaymentSucceededHandler(Notifier).HandleAsync(paid, CancellationToken.None);

        var email = Assert.Single(_email.Sent);
        Assert.Equal("Payment received", email.Subject);
        Assert.Contains($"payment of 300.00 EUR for order {_orderId}", email.Body, StringComparison.Ordinal);
        var notification = Assert.Single(_notifications.Notifications);
        Assert.Equal((NotificationKind.PaymentReceived, paymentId, _orderId), (notification.Kind, notification.AboutId, notification.OrderId.Value));
    }

    [Fact]
    public async Task A_shipment_is_emailed_with_its_tracking_number_and_recorded_against_the_shipment()
    {
        var shipmentId = Guid.NewGuid();
        var shipped = new ShipmentShippedIntegrationEvent(shipmentId, _orderId, _customerId, "1Z999AA10123456784", Now);

        await new ShipmentShippedHandler(Notifier).HandleAsync(shipped, CancellationToken.None);

        var email = Assert.Single(_email.Sent);
        Assert.Equal("Your order has shipped", email.Subject);
        Assert.Contains("Tracking number: 1Z999AA10123456784", email.Body, StringComparison.Ordinal);
        var notification = Assert.Single(_notifications.Notifications);
        Assert.Equal((NotificationKind.OrderShipped, shipmentId, _orderId), (notification.Kind, notification.AboutId, notification.OrderId.Value));
    }

    [Fact]
    public async Task One_order_gets_one_email_of_each_kind()
    {
        // Different kinds about the same order don't stop each other: each has its own key (N2).
        var paid = new PaymentSucceededIntegrationEvent(Guid.NewGuid(), _orderId, _customerId, 300m, "EUR", Now);

        await new OrderPlacedHandler(Notifier).HandleAsync(Placed, CancellationToken.None);
        await new PaymentSucceededHandler(Notifier).HandleAsync(paid, CancellationToken.None);

        Assert.Equal(2, _email.Sent.Count);
    }
}
