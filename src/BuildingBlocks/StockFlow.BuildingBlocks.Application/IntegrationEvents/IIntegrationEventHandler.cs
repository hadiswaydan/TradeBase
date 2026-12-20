using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.BuildingBlocks.Application.IntegrationEvents;

/// <summary>
/// Reacts to another module's integration event. The Worker calls it after the event's commit,
/// once per handler registered for <typeparamref name="TEvent"/> (OB3).
/// </summary>
/// <remarks>
/// <para>
/// <b>Database changes are safe.</b> The handler runs in its own scope; the dispatcher commits
/// its staged changes together with marking the message processed. A handler doesn't commit.
/// </para>
/// <para>
/// <b>Everything else may happen twice.</b> If something fails after an email was sent, the
/// message is delivered again, to every handler. So a handler must cope with seeing the same
/// event twice: check whether the work was already done, or make doing it twice harmless.
/// </para>
/// </remarks>
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
