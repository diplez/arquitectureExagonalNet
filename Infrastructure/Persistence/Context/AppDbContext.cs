using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace ArquicExagonal.Infrastructure.Persistence.Context;

/// <summary>
/// Contexto principal de EF Core.
/// Aplica automáticamente todas las IEntityTypeConfiguration del ensamblado.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Aplica todas las configuraciones IEntityTypeConfiguration<T> del ensamblado
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        base.OnModelCreating(modelBuilder);
    }
}
