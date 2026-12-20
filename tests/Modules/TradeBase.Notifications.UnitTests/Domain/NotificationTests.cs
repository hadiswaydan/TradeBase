using TradeBase.Notifications.Domain.Notifications;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Notifications.UnitTests.TestData;

namespace TradeBase.Notifications.UnitTests.Domain;

public sealed class NotificationTests
{
    [Fact]
    public void A_sent_notification_keeps_what_was_sent_trimmed()
    {
        var orderId = OrderId.New();
        var customerId = CustomerId.New();

        var notification = Notification.Sent(
            NotificationKind.OrderPlaced,
            orderId.Value,
            customerId,
            orderId,
            "  buyer@example.test ",
            " We received your order ",
            " Hello. ",
            Now);

        Assert.Equal(NotificationKind.OrderPlaced, notification.Kind);
        Assert.Equal(orderId.Value, notification.AboutId);
        Assert.Equal(customerId, notification.CustomerId);
        Assert.Equal(("buyer@example.test", "We received your order", "Hello."), (notification.Recipient, notification.Subject, notification.Body));
        Assert.Equal(Now, notification.SentAt);
    }

    [Theory]
    [InlineData("", "Subject", "Body")]
    [InlineData("buyer@example.test", "  ", "Body")]
    [InlineData("buyer@example.test", "Subject", "")]
    public void Blank_text_is_a_bug(string recipient, string subject, string body)
    {
        Assert.Throws<ArgumentException>(() => Notification.Sent(
            NotificationKind.OrderPlaced, Guid.NewGuid(), CustomerId.New(), OrderId.New(), recipient, subject, body, Now));
    }

    [Fact]
    public void A_subject_longer_than_the_maximum_is_a_bug()
    {
        var subject = new string('x', Notification.SubjectMaxLength + 1);

        Assert.Throws<ArgumentException>(() => Notification.Sent(
            NotificationKind.OrderPlaced, Guid.NewGuid(), CustomerId.New(), OrderId.New(), "buyer@example.test", subject, "Body", Now));
    }

    [Fact]
    public void A_notification_about_nothing_is_a_bug()
    {
        Assert.Throws<ArgumentException>(() => Notification.Sent(
            NotificationKind.OrderPlaced, Guid.Empty, CustomerId.New(), OrderId.New(), "buyer@example.test", "Subject", "Body", Now));
    }
}
