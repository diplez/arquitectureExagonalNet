using ArquicExagonal.Domain.Interfaces.Repositories;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArquicExagonal.Application.Common.Behaviors;

/// <summary>
/// Tercer behavior del pipeline: envuelve automáticamente cada Command en una transacción DB.
/// Solo aplica a requests que implementen ITransactionalRequest (opt-in).
///
/// IUnitOfWork se resuelve de forma perezosa desde IServiceProvider (en vez de por
/// constructor) para que requests no transaccionales (ej. queries de Analytics contra
/// Trino/Iceberg) no disparen la conexión a MySQL de AppDbContext: MediatR construye
/// este behavior para TODO request, y AddDbContext con ServerVersion.AutoDetect intenta
/// conectar a MySQL en cuanto se resuelve IUnitOfWork/AppDbContext.
/// </summary>
public class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TransactionBehavior<TRequest, TResponse>> _logger;

    public TransactionBehavior(IServiceProvider serviceProvider, ILogger<TransactionBehavior<TRequest, TResponse>> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        // Solo aplica a Commands marcados como transaccionales
        if (request is not ITransactionalRequest)
            return await next();

        var unitOfWork = _serviceProvider.GetRequiredService<IUnitOfWork>();
        var requestName = typeof(TRequest).Name;
        _logger.LogInformation("[TRANSACTION] Begin for {Request}", requestName);

        await unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var response = await next();
            await unitOfWork.CommitTransactionAsync(ct);
            _logger.LogInformation("[TRANSACTION] Committed for {Request}", requestName);
            return response;
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(ct);
            _logger.LogWarning("[TRANSACTION] Rolled back for {Request}", requestName);
            throw;
        }
    }
}

/// <summary>
/// Marcar un Command con esta interfaz para que sea ejecutado en una transacción DB.
/// </summary>
public interface ITransactionalRequest { }
