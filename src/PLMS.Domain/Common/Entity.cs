namespace PLMS.Domain.Common;

public abstract class Entity<TKey> where TKey : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected Entity(TKey id) => Id = id;

    public TKey Id { get; }

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
