using ArquicExagonal.Domain.Entities;
using ArquicExagonal.Domain.Interfaces.Repositories;
using ArquicExagonal.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace ArquicExagonal.Infrastructure.Persistence.Repositories;

/// <summary>
/// Adaptador de salida: implementación concreta de IProductRepository usando EF Core.
/// </summary>
public class ProductRepository : BaseRepository<Product>, IProductRepository
{
    public ProductRepository(AppDbContext context) : base(context) { }

    public async Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) =>
        await DbSet.AnyAsync(p => p.Name == name, ct);
}
