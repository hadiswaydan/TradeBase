using System.Text.Json;
using TradeBase.SharedKernel.IntegrationEvents;

namespace TradeBase.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// One integration event waiting to be delivered, or already delivered: a row of
/// <c>outbox.OutboxMessages</c> (OB1). Written in the same transaction as the change it
/// describes, so the event exists if and only if the change was committed.
/// </summary>
public sealed class OutboxMessage
{
    public const int TypeMaxLength = 300;
    public const int LastErrorMaxLength = 2000;

    /// <summary>After this many failed deliveries the dispatcher stops trying (OB4).</summary>
    public const int MaxAttempts = 5;

    private OutboxMessage(Guid id, string type, string content, DateTimeOffset occurredAt)
    {
        Id = id;
        Type = type;
        Content = content;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; }

    /// <summary>
    /// The event's type as <c>Namespace.Type, Assembly</c>, enough for
    /// <see cref="System.Type.GetType(string)"/> to find it again (OB5).
    /// </summary>
    public string Type { get; }

    /// <summary>The event, as JSON.</summary>
    public string Content { get; }

    public DateTimeOffset OccurredAt { get; }

    /// <summary>When every handler succeeded and the message was committed as done. Null until then.</summary>
    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>Failed deliveries so far.</summary>
    public int Attempts { get; private set; }

    /// <summary>The last failure's message, for whoever looks into a stuck message.</summary>
    public string? LastError { get; private set; }

    public static OutboxMessage From(IIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var eventType = integrationEvent.GetType();
        var type = $"{eventType.FullName}, {eventType.Assembly.GetName().Name}";

        // Serialized as its real type; as IIntegrationEvent it would keep only OccurredAt.
        var content = JsonSerializer.Serialize(integrationEvent, eventType);

        return new OutboxMessage(Guid.CreateVersion7(), type, content, integrationEvent.OccurredAt);
    }

    /// <summary>Turns the JSON back into the event it was written from.</summary>
    /// <exception cref="InvalidOperationException">The event's type no longer exists.</exception>
    public IIntegrationEvent ReadEvent()
    {
        var eventType = System.Type.GetType(Type)
            ?? throw new InvalidOperationException($"The integration event type '{Type}' was not found.");

        var integrationEvent = JsonSerializer.Deserialize(Content, eventType) as IIntegrationEvent;
        if (integrationEvent is null)
        {
            throw new InvalidOperationException($"Message {Id} could not be read as '{Type}'.");
        }

        return integrationEvent;
    }

    public void MarkProcessed(DateTimeOffset now) => ProcessedAt = now;

    public void RecordFailure(string error)
    {
        ArgumentNullException.ThrowIfNull(error);

        Attempts++;
        LastError = error.Length <= LastErrorMaxLength ? error : error[..LastErrorMaxLength];
    }
}
