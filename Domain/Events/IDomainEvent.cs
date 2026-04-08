namespace ArquicExagonal.Domain.Events;

/// <summary>
/// Marcador para eventos de dominio.
/// Los eventos representan algo que ocurrió en el dominio.
/// </summary>
public interface IDomainEvent
{
    DateTime OccurredOn { get; }
}
