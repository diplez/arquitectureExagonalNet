using ArquicExagonal.Domain.Interfaces.Repositories;
using ArquicExagonal.Domain.Interfaces.Repositories.Analytics;
using ArquicExagonal.Domain.Interfaces.Services;
using ArquicExagonal.Infrastructure.Analytics.Repositories;
using ArquicExagonal.Infrastructure.Analytics.Trino;
using ArquicExagonal.Infrastructure.Persistence.Context;
using ArquicExagonal.Infrastructure.Persistence.Repositories;
using ArquicExagonal.Infrastructure.Persistence.UnitOfWork;
using ArquicExagonal.Infrastructure.Services.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ArquicExagonal.Infrastructure.DependencyInjection;

/// <summary>
/// Punto único de registro de todos los servicios de infraestructura.
/// Se llama desde Program.cs con builder.Services.AddInfrastructure(config).
/// </summary>
public static class InfrastructureExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Base de datos
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseMySql(
                connectionString,
                ServerVersion.AutoDetect(connectionString),
                mysql =>
                {
                    mysql.CommandTimeout(30);
                    mysql.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorNumbersToAdd: null);
                })
        );

        // Unit of Work
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Repositorios
        services.AddScoped<IProductRepository, ProductRepository>();

        // Email
        services.Configure<EmailOptions>(
            configuration.GetSection(EmailOptions.SectionName));
        services.AddScoped<IEmailService, SmtpEmailService>();

        // Analytics (Iceberg vía Trino)
        services.Configure<TrinoOptions>(
            configuration.GetSection(TrinoOptions.SectionName));
        services.AddSingleton<TrinoConnectionFactory>();
        services.AddScoped<IAnalyticsQueryRepository, TrinoAnalyticsQueryRepository>();

        return services;
    }
}
