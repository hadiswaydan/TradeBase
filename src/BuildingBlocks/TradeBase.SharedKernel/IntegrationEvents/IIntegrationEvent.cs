namespace TradeBase.SharedKernel.IntegrationEvents;

/// <summary>
/// Something a module tells other modules happened, after it was committed (F4). Defined in the
/// module's Contracts project, so other modules can read it without seeing its domain.
/// </summary>
/// <remarks>
/// <para>
/// Stored as JSON in the outbox, so it holds plain values (<c>Guid</c>, <c>decimal</c>,
/// <c>string</c>), not the domain's types: any module can read it without converters.
/// </para>
/// <para>
/// <b>It is a public contract.</b> Unprocessed messages name the event's type, so renaming the
/// class or removing a property would strand them. A change that isn't backward compatible
/// is a new event.
/// </para>
/// </remarks>
public interface IIntegrationEvent
{
    /// <summary>When it happened in the module that raised it, not when it was delivered.</summary>
    DateTimeOffset OccurredAt { get; }
}
