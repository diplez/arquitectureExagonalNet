using ArquicExagonal.Application.Common.Behaviors;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace ArquicExagonal.Application.DependencyInjection;

/// <summary>
/// Punto único de registro de todos los servicios de Application.
/// Se llama desde Program.cs con builder.Services.AddApplication().
/// </summary>
public static class ApplicationExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        // MediatR: registra handlers del ensamblado
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));

        // AutoMapper: registra perfiles del ensamblado
        services.AddAutoMapper(assembly);

        // FluentValidation: registra todos los validators del ensamblado
        services.AddValidatorsFromAssembly(assembly);

        // Pipeline de MediatR en orden: Logging → Validation → Transaction → Handler
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));

        return services;
    }
}
