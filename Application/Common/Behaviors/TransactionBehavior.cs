using ArquicExagonal.Domain.Interfaces.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ArquicExagonal.Application.Common.Behaviors;

/// <summary>
/// Tercer behavior del pipeline: envuelve automáticamente cada Command en una transacción DB.
/// Solo aplica a requests que implementen ITransactionalRequest (opt-in).
/// </summary>
public class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<TransactionBehavior<TRequest, TResponse>> _logger;

    public TransactionBehavior(IUnitOfWork unitOfWork, ILogger<TransactionBehavior<TRequest, TResponse>> logger)
    {
        _unitOfWork = unitOfWork;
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

        var requestName = typeof(TRequest).Name;
        _logger.LogInformation("[TRANSACTION] Begin for {Request}", requestName);

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var response = await next();
            await _unitOfWork.CommitTransactionAsync(ct);
            _logger.LogInformation("[TRANSACTION] Committed for {Request}", requestName);
            return response;
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            _logger.LogWarning("[TRANSACTION] Rolled back for {Request}", requestName);
            throw;
        }
    }
}

/// <summary>
/// Marcar un Command con esta interfaz para que sea ejecutado en una transacción DB.
/// </summary>
public interface ITransactionalRequest { }
