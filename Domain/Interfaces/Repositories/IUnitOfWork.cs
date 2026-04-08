namespace ArquicExagonal.Domain.Interfaces.Repositories;

/// <summary>
/// Puerto de salida: coordina transacciones entre múltiples repositorios.
/// Garantiza que varios cambios se persisten o revierten como una unidad.
/// </summary>
public interface IUnitOfWork : IDisposable
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitTransactionAsync(CancellationToken ct = default);
    Task RollbackTransactionAsync(CancellationToken ct = default);
}
