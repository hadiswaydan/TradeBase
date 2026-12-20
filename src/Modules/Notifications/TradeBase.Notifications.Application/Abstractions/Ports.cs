using TradeBase.BuildingBlocks.Application.Queries;
using TradeBase.Notifications.Domain.Notifications;

namespace TradeBase.Notifications.Application.Abstractions;

// What the use cases need from outside, implemented in Infrastructure.

/// <summary>Stages notifications; the outbox dispatcher's commit saves them (OB3).</summary>
public interface INotificationRepository
{
    /// <summary>True if this email was already sent: same kind, same thing, same recipient (N2).</summary>
    Task<bool> ExistsAsync(NotificationKind kind, Guid aboutId, string recipient, CancellationToken cancellationToken);

    void Add(Notification notification);
}

/// <summary>
/// Sends an email. A port, like Payments' gateway: the simulation writes it to the log (N4); a
/// real one would call an email service. Throws if it can't send, so the outbox retries.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record EmailMessage(string To, string Subject, string Body);

/// <summary>Read-only queries, as in the other modules.</summary>
public interface INotificationsReadStore
{
    /// <summary>Newest first.</summary>
    Task<PagedResult<NotificationSummary>> ListForCustomerAsync(
        Guid customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}

/// <param name="Kind"><c>OrderPlaced</c>, <c>PaymentReceived</c> or <c>OrderShipped</c>.</param>
public sealed record NotificationSummary(
    Guid NotificationId,
    string Kind,
    Guid OrderId,
    string Recipient,
    string Subject,
    string Body,
    DateTimeOffset SentAt);
