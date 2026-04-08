using ArquicExagonal.Domain.Entities;

namespace ArquicExagonal.Domain.Interfaces.Repositories;

/// <summary>
/// Puerto de salida específico para Product.
/// Extiende IRepository<T> con queries propias de esta entidad.
/// </summary>
public interface IProductRepository : IRepository<Product>
{
    Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default);
}
