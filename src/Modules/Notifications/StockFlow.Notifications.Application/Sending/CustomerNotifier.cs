using StockFlow.Identity.Contracts;
using StockFlow.Notifications.Application.Abstractions;
using StockFlow.Notifications.Domain.Notifications;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Notifications.Application.Sending;

/// <summary>
/// What every event handler does once it has chosen its words: find who to write to, send each
/// of them the email once, and record it (N1–N3).
/// </summary>
public sealed class CustomerNotifier(
    ICustomerDirectory directory,
    IEmailSender emailSender,
    INotificationRepository notifications,
    TimeProvider clock)
{
    /// <summary>Who to write to, from Identity (N3).</summary>
    /// <exception cref="InvalidOperationException">
    /// Identity doesn't know the customer. Every order has a registered customer, so this is a
    /// bug; throwing makes the outbox record it and try again (OB4).
    /// </exception>
    public async Task<CustomerContact> FindContactAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var contact = await directory.GetContactAsync(new CustomerId(customerId), cancellationToken);
        if (contact is null)
        {
            throw new InvalidOperationException($"Customer {customerId} was not found in Identity.");
        }

        return contact;
    }

    /// <summary>
    /// Sends <paramref name="text"/> to every email address of <paramref name="contact"/> that
    /// hasn't had this notification yet, and records each one.
    /// </summary>
    /// <param name="aboutId">See <see cref="Notification.AboutId"/>.</param>
    public async Task SendAsync(
        CustomerContact contact,
        NotificationKind kind,
        Guid aboutId,
        Guid orderId,
        EmailText text,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(text);

        foreach (var recipient in contact.Emails)
        {
            // A repeated event (OB3): this person already has this email.
            if (await notifications.ExistsAsync(kind, aboutId, recipient, cancellationToken))
            {
                continue;
            }

            await emailSender.SendAsync(new EmailMessage(recipient, text.Subject, text.Body), cancellationToken);

            var notification = Notification.Sent(
                kind,
                aboutId,
                new CustomerId(contact.CustomerId),
                new OrderId(orderId),
                recipient,
                text.Subject,
                text.Body,
                clock.GetUtcNow());
            notifications.Add(notification);
        }
    }
}
