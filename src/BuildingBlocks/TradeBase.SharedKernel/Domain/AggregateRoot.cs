namespace TradeBase.SharedKernel.Domain;

/// <summary>
/// The entry point of an aggregate: the only object outside code may hold and call.
/// It can record domain events. When the unit of work commits, each module's mapper turns the
/// events other modules should hear about into integration events, written to the outbox in the
/// same transaction and delivered by the Worker after the commit (F4).
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>Called by the unit of work once it has written the events to the outbox.</summary>
    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }
}
