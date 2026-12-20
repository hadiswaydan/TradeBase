using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Notifications.Domain.Notifications;

/// <summary>
/// One email sent to one person: the record that it was sent, and exactly what it said.
/// </summary>
/// <remarks>
/// <para>
/// It is created only once the email has gone out, so it never changes afterwards and has no
/// status. "Not sent yet" is not stored here: the outbox message that would cause it is still
/// waiting (N1).
/// </para>
/// <para>
/// <b>At most one per kind, thing and recipient</b> (<see cref="Kind"/>,
/// <see cref="AboutId"/>, <see cref="Recipient"/>), enforced by a unique index. That is how a
/// repeated event is recognised and sends nothing (N2).
/// </para>
/// </remarks>
public sealed class Notification : AggregateRoot<NotificationId>
{
    public const int RecipientMaxLength = 256;
    public const int SubjectMaxLength = 200;
    public const int BodyMaxLength = 4000;

    private Notification(
        NotificationId id,
        NotificationKind kind,
        Guid aboutId,
        CustomerId customerId,
        OrderId orderId,
        string recipient,
        string subject,
        string body,
        DateTimeOffset sentAt)
        : base(id)
    {
        Kind = kind;
        AboutId = aboutId;
        CustomerId = customerId;
        OrderId = orderId;
        Recipient = recipient;
        Subject = subject;
        Body = body;
        SentAt = sentAt;
    }

    // For EF Core only; see Product. EF sets every property from the row.
#pragma warning disable CS8618
    private Notification()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public NotificationKind Kind { get; }

    /// <summary>
    /// What it is about, by the kind: the order for <see cref="NotificationKind.OrderPlaced"/>,
    /// the payment for <see cref="NotificationKind.PaymentReceived"/>, the shipment for
    /// <see cref="NotificationKind.OrderShipped"/>.
    /// </summary>
    public Guid AboutId { get; }

    public CustomerId CustomerId { get; }

    /// <summary>The order it concerns, whatever the kind, so a customer can find it.</summary>
    public OrderId OrderId { get; }

    /// <summary>The email address it went to, as it was when sent.</summary>
    public string Recipient { get; }

    public string Subject { get; }

    public string Body { get; }

    public DateTimeOffset SentAt { get; }

    /// <summary>Records an email that has just been sent.</summary>
    /// <exception cref="ArgumentException">A blank or too long recipient, subject or body: a bug in the caller.</exception>
    public static Notification Sent(
        NotificationKind kind,
        Guid aboutId,
        CustomerId customerId,
        OrderId orderId,
        string recipient,
        string subject,
        string body,
        DateTimeOffset sentAt)
    {
        ArgumentNullException.ThrowIfNull(customerId);
        ArgumentNullException.ThrowIfNull(orderId);

        if (aboutId == Guid.Empty)
        {
            throw new ArgumentException("A notification must be about something.", nameof(aboutId));
        }

        RequireText(recipient, RecipientMaxLength, nameof(recipient));
        RequireText(subject, SubjectMaxLength, nameof(subject));
        RequireText(body, BodyMaxLength, nameof(body));

        return new Notification(
            NotificationId.New(),
            kind,
            aboutId,
            customerId,
            orderId,
            recipient.Trim(),
            subject.Trim(),
            body.Trim(),
            sentAt);
    }

    private static void RequireText(string value, int maxLength, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maxLength)
        {
            throw new ArgumentException($"Must be 1-{maxLength} characters.", parameterName);
        }
    }
}
