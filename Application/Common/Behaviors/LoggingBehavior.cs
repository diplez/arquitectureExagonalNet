using MediatR;
using Microsoft.Extensions.Logging;

namespace ArquicExagonal.Application.Common.Behaviors;

/// <summary>
/// Primer behavior del pipeline: registra entrada y salida de cada request MediatR.
/// Permite tracing completo sin instrumentar cada handler manualmente.
/// </summary>
public class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger) =>
        _logger = logger;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        var requestName = typeof(TRequest).Name;

        _logger.LogInformation("[START] {Request} {@RequestData}", requestName, request);

        var response = await next();

        _logger.LogInformation("[END] {Request}", requestName);

        return response;
    }
}
