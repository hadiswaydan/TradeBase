namespace TradeBase.Notifications.Domain.Notifications;

/// <summary>Identifies one sent notification. Used only inside Notifications (D7).</summary>
public sealed record NotificationId
{
    public NotificationId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A notification ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    public static NotificationId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
