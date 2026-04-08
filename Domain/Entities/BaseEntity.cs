using ArquicExagonal.Domain.Events;

namespace ArquicExagonal.Domain.Entities;

/// <summary>
/// Clase base para todas las entidades del dominio.
/// Centraliza Id y eventos de dominio.
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; protected set; }

    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void AddDomainEvent(IDomainEvent domainEvent) =>
        _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() =>
        _domainEvents.Clear();
}
