using StockFlow.Identity.Contracts;
using StockFlow.Notifications.Application.Abstractions;
using StockFlow.Notifications.Domain.Notifications;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Notifications.UnitTests.Application;

// In-memory stand-ins, as in the other modules' tests. Identity is faked through its contract,
// exactly as Notifications sees it.

/// <summary>Identity's directory. <see cref="Add"/> a customer to make it exist.</summary>
internal sealed class FakeCustomerDirectory : ICustomerDirectory
{
    private readonly Dictionary<Guid, CustomerContact> _contacts = [];

    public void Add(CustomerContact contact) => _contacts[contact.CustomerId] = contact;

    public Task<CustomerContact?> GetContactAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        Task.FromResult(_contacts.GetValueOrDefault(customerId.Value));
}

/// <summary>Keeps every email "sent", or throws when <see cref="Fails"/> is set.</summary>
internal sealed class FakeEmailSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];

    public bool Fails { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (Fails)
        {
            throw new InvalidOperationException("The email service is down.");
        }

        Sent.Add(message);
        return Task.CompletedTask;
    }
}

internal sealed class FakeNotificationRepository : INotificationRepository
{
    public List<Notification> Notifications { get; } = [];

    public Task<bool> ExistsAsync(NotificationKind kind, Guid aboutId, string recipient, CancellationToken cancellationToken)
    {
        foreach (var notification in Notifications)
        {
            if (notification.Kind == kind && notification.AboutId == aboutId && notification.Recipient == recipient)
            {
                return Task.FromResult(true);
            }
        }

        return Task.FromResult(false);
    }

    public void Add(Notification notification) => Notifications.Add(notification);
}

/// <summary>A clock that always says <see cref="TestData.Now"/> (F3).</summary>
internal sealed class TestClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => TestData.Now;
}
