using ArquicExagonal.Domain.Entities;
using System.Linq.Expressions;

namespace ArquicExagonal.Domain.Interfaces.Repositories;

/// <summary>
/// Puerto de salida: contrato genérico para acceso a datos.
/// La implementación vive en Infrastructure; el Domain solo conoce esta interfaz.
/// </summary>
public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}
