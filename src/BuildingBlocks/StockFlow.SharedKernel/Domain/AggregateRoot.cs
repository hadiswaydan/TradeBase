namespace StockFlow.SharedKernel.Domain;

/// <summary>
/// The entry point of an aggregate: the only object outside code may hold and call.
/// It can record domain events, which infrastructure turns into outbox messages in the same
/// transaction and handles after commit (F4).
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>Called by infrastructure once the events have been written to the outbox.</summary>
    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }
}
