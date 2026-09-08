# 3. Arquitectura propuesta: Iceberg como contexto de Analytics dentro de la hexagonal existente

## 3.1 Principio rector

**No se toca el dominio transaccional actual** (`Product`, `IProductRepository`, `AppDbContext`/MySQL). Iceberg se agrega como un **nuevo contexto delimitado, de solo lectura, para analítica/reporting**, respetando exactamente la misma regla de dependencia ya documentada del proyecto:

```
Domain (interfaz de puerto) → Application (query + handler) → Infrastructure (adaptador Trino) → API (controller)
```

Se trata como **un puerto de salida más** (igual que `IEmailService` hoy), no como un reemplazo de `IProductRepository`.

## 3.2 Vista de contenedores (dato + infraestructura)

```
┌───────────────────────┐        binlog        ┌───────────┐   eventos CDC   ┌────────────────────────┐
│   MySQL (OLTP)         │ ───────────────────► │ Debezium  │ ──────────────►│  Kafka (topics CDC)     │
│  ArquicExagonal.API    │                       │ connector │                 └───────────┬────────────┘
│  escribe vía EF Core   │                       └───────────┘                             │
└───────────────────────┘                                                                   ▼
                                                                                 ┌────────────────────────┐
                                                                                 │ Iceberg Kafka Sink      │
                                                                                 │ Connector               │
                                                                                 └───────────┬────────────┘
                                                                                              ▼
┌────────────────────────┐   SQL (ADO.NET)   ┌───────────┐   lee/escribe   ┌───────────────────────────┐
│ ArquicExagonal.API      │ ─────────────────►│  Trino     │ ───────────────►│ Tablas Iceberg              │
│  (mismo proceso .NET,   │                    │  (Iceberg  │                 │ (Parquet en S3 / MinIO)     │
│  nuevo contexto         │                    │  connector)│◄──metadata──── │ + REST Catalog              │
│  "Analytics")           │                    └───────────┘                 └───────────────────────────┘
└────────────────────────┘
```

- La **API .NET nunca escribe directamente en Iceberg**: solo lee (analítica/reporting) vía Trino.
- La **ingesta** (MySQL → Iceberg) es responsabilidad de infraestructura de datos (Debezium + Kafka Connect), fuera del proceso .NET.
- Para un MVP sin Kafka, la ingesta puede ser un **job batch** (script SQL de Trino o un `IHostedService`/consola separada) — ver [05-plan-implementacion-fases.md](./05-plan-implementacion-fases.md), Fase 2 (alternativa simple).

## 3.3 Estructura de carpetas propuesta

Siguiendo el mismo patrón por capas que ya usa el proyecto (`Domain/`, `Application/`, `Infrastructure/`, `ArquicExagonal/` como API), pero con un **feature nuevo** `Analytics` en cada capa:

```
Domain/
├── Interfaces/
│   └── Repositories/
│       └── Analytics/
│           └── IAnalyticsQueryRepository.cs   ← nuevo puerto de salida (solo lectura)
└── Entities/
    └── Analytics/
        └── ProductSalesSnapshot.cs            ← modelo de solo lectura (no es una entidad transaccional)

Application/
├── DTOs/
│   └── Analytics/
│       └── ProductSalesReportDto.cs
└── UseCases/
    └── Analytics/
        └── Queries/
            └── GetProductSalesHistory/
                ├── GetProductSalesHistoryQuery.cs
                ├── GetProductSalesHistoryQueryValidator.cs
                └── GetProductSalesHistoryQueryHandler.cs

Infrastructure/
├── Analytics/
│   ├── Trino/
│   │   ├── TrinoConnectionFactory.cs
│   │   └── TrinoOptions.cs                    ← config validada (host, catalog, auth)
│   └── Repositories/
│       └── TrinoAnalyticsQueryRepository.cs   ← implementa IAnalyticsQueryRepository
└── DependencyInjection/
    └── InfrastructureExtensions.cs            ← se agrega AddAnalyticsInfrastructure(...)

ArquicExagonal/ (API)
└── Controllers/
    └── AnalyticsController.cs
```

Esto es **exactamente el mismo flujo de 10 pasos** ya documentado para casos de uso transaccionales (`Product`), aplicado a un caso de uso de *solo lectura*: no hay `Command`, solo `Query`; no hay `IUnitOfWork.SaveChangesAsync` porque no se escribe.

## 3.4 Puerto de dominio (Domain)

```csharp
// Domain/Interfaces/Repositories/Analytics/IAnalyticsQueryRepository.cs
namespace ArquicExagonal.Domain.Interfaces.Repositories.Analytics;

public interface IAnalyticsQueryRepository
{
    Task<IReadOnlyList<ProductSalesSnapshot>> GetProductSalesHistoryAsync(
        int productId,
        DateOnly from,
        DateOnly to,
        CancellationToken ct = default);
}
```

```csharp
// Domain/Entities/Analytics/ProductSalesSnapshot.cs
namespace ArquicExagonal.Domain.Entities.Analytics;

// Modelo de lectura del lago analítico: no tiene comportamiento de dominio ni invariantes,
// es una proyección de datos históricos (no confundir con la entidad transaccional Product).
public record ProductSalesSnapshot(
    int ProductId,
    DateOnly SnapshotDate,
    decimal TotalRevenue,
    int UnitsSold);
```

## 3.5 Caso de uso (Application)

```csharp
// Application/UseCases/Analytics/Queries/GetProductSalesHistory/GetProductSalesHistoryQuery.cs
public record GetProductSalesHistoryQuery(int ProductId, DateOnly From, DateOnly To)
    : IRequest<IReadOnlyList<ProductSalesReportDto>>;

public class GetProductSalesHistoryQueryValidator : AbstractValidator<GetProductSalesHistoryQuery>
{
    public GetProductSalesHistoryQueryValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.From).LessThanOrEqualTo(x => x.To);
    }
}

public class GetProductSalesHistoryQueryHandler
    : IRequestHandler<GetProductSalesHistoryQuery, IReadOnlyList<ProductSalesReportDto>>
{
    private readonly IAnalyticsQueryRepository _analyticsRepository;
    private readonly IMapper _mapper;

    public GetProductSalesHistoryQueryHandler(
        IAnalyticsQueryRepository analyticsRepository, IMapper mapper)
    {
        _analyticsRepository = analyticsRepository;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<ProductSalesReportDto>> Handle(
        GetProductSalesHistoryQuery request, CancellationToken ct)
    {
        var snapshots = await _analyticsRepository.GetProductSalesHistoryAsync(
            request.ProductId, request.From, request.To, ct);

        return _mapper.Map<IReadOnlyList<ProductSalesReportDto>>(snapshots);
    }
}
```

> El pipeline de `MediatR` (`LoggingBehavior` → `ValidationBehavior` → `TransactionBehavior` → `Handler`) ya documentado para el proyecto aplica igual aquí, salvo que `TransactionBehavior` debe **excluir** los `Query` de Analytics (no hay transacción MySQL que abrir; Trino maneja su propia consistencia). Revisar el behavior existente para que solo envuelva `IRequest` que implementen una marca `ITransactionalRequest` (o filtrar por sufijo `Command`).

## 3.6 Adaptador de infraestructura (Infrastructure) — Trino

```csharp
// Infrastructure/Analytics/Trino/TrinoOptions.cs
public class TrinoOptions
{
    public required string Server { get; init; }        // https://trino.internal:8443
    public required string Catalog { get; init; }        // "iceberg"
    public required string Schema { get; init; }          // "sales"
    public string? User { get; init; }
    public string? Token { get; init; }                   // JWT si aplica
}
```

```csharp
// Infrastructure/Analytics/Trino/TrinoConnectionFactory.cs
using Trino.Client;

public class TrinoConnectionFactory
{
    private readonly TrinoOptions _options;
    public TrinoConnectionFactory(IOptions<TrinoOptions> options) => _options = options.Value;

    public TrinoConnection Create()
    {
        var properties = new TrinoConnectionProperties
        {
            Catalog = _options.Catalog,
            Schema = _options.Schema,
            Server = new Uri(_options.Server),
            Auth = _options.Token is not null
                ? new TrinoJWTAuth(_options.Token)
                : null,
        };

        return new TrinoConnection(properties);
    }
}
```

```csharp
// Infrastructure/Analytics/Repositories/TrinoAnalyticsQueryRepository.cs
public class TrinoAnalyticsQueryRepository : IAnalyticsQueryRepository
{
    private readonly TrinoConnectionFactory _connectionFactory;

    public TrinoAnalyticsQueryRepository(TrinoConnectionFactory connectionFactory)
        => _connectionFactory = connectionFactory;

    public async Task<IReadOnlyList<ProductSalesSnapshot>> GetProductSalesHistoryAsync(
        int productId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        using var connection = _connectionFactory.Create();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT product_id, snapshot_date, total_revenue, units_sold
            FROM product_sales_daily
            WHERE product_id = ? AND snapshot_date BETWEEN ? AND ?
            ORDER BY snapshot_date
            """;
        // NOTA: usar siempre parámetros (nunca interpolar valores en el SQL) para evitar
        // inyección SQL, igual que con cualquier otro adaptador de datos del proyecto.
        command.Parameters.Add(productId);
        command.Parameters.Add(from.ToDateTime(TimeOnly.MinValue));
        command.Parameters.Add(to.ToDateTime(TimeOnly.MinValue));

        var result = new List<ProductSalesSnapshot>();
        using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new ProductSalesSnapshot(
                reader.GetInt32(0),
                DateOnly.FromDateTime(reader.GetDateTime(1)),
                reader.GetDecimal(2),
                reader.GetInt32(3)));
        }
        return result;
    }
}
```

> Verificar en el momento de implementar si `Trino.Data.ADO` ya soporta parámetros posicionales (`?`) de forma nativa o si el cliente aún requiere interpolar valores validados manualmente en esta versión pre-1.0 — esto es parte de la Fase 3 (spike) en el plan de implementación.

## 3.7 Registro en DI

```csharp
// Infrastructure/DependencyInjection/InfrastructureExtensions.cs
public static IServiceCollection AddAnalyticsInfrastructure(
    this IServiceCollection services, IConfiguration config)
{
    services.AddOptions<TrinoOptions>()
        .Bind(config.GetSection("Analytics:Trino"))
        .ValidateDataAnnotations()
        .ValidateOnStart();

    services.AddSingleton<TrinoConnectionFactory>();
    services.AddScoped<IAnalyticsQueryRepository, TrinoAnalyticsQueryRepository>();
    return services;
}
```

```json
// appsettings.json — nueva sección
{
  "Analytics": {
    "Trino": {
      "Server": "http://localhost:8080",
      "Catalog": "iceberg",
      "Schema": "sales",
      "User": "arquicexagonal-api"
    }
  }
}
```

## 3.8 Controller (API)

```csharp
// ArquicExagonal/Controllers/AnalyticsController.cs
[ApiController]
[Route("api/analytics/[controller]")]
public class ProductSalesController : ControllerBase
{
    private readonly IMediator _mediator;
    public ProductSalesController(IMediator mediator) => _mediator = mediator;

    [HttpGet("{productId:int}/history")]
    public async Task<ActionResult<IReadOnlyList<ProductSalesReportDto>>> GetHistory(
        int productId, [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        var query = new GetProductSalesHistoryQuery(productId, from, to);
        return Ok(await _mediator.Send(query, ct));
    }
}
```

## 3.9 Por qué esto respeta la regla de dependencia

- `Domain` define `IAnalyticsQueryRepository` y `ProductSalesSnapshot` sin conocer Trino ni Iceberg.
- `Application` solo depende de `Domain` (el puerto), igual que con `IProductRepository`.
- `Infrastructure` es la única capa que sabe que existe Trino/Iceberg — si mañana se reemplaza Trino por Dremio o por un sidecar Python, **solo cambia esta capa**.
- `API` no cambia de patrón: sigue usando `IMediator`.

Este diseño es intencionalmente el mismo que ya usa el proyecto para `IEmailService`: un puerto de salida más, con un adaptador reemplazable.
