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

> El pipeline de `MediatR` (`LoggingBehavior` → `ValidationBehavior` → `TransactionBehavior` → `Handler`) ya documentado para el proyecto aplica igual aquí. `TransactionBehavior` ya es opt-in vía `ITransactionalRequest` (los `Query` de Analytics no la implementan), **pero** se encontró y corrigió un bug real: el behavior recibía `IUnitOfWork` por constructor, lo que hacía que MediatR intentara conectar a MySQL (vía `AppDbContext`/`ServerVersion.AutoDetect`) para **cualquier** request, incluidos los no transaccionales. Se corrigió resolviendo `IUnitOfWork` de forma perezosa desde `IServiceProvider` dentro de `Handle()` — ver `Application/Common/Behaviors/TransactionBehavior.cs`. Sin este fix, Analytics fallaba si MySQL no estaba disponible, pese a no depender de MySQL.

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
// Verificado con Trino.Client.ADO 1.0.11: las clases reales viven en
// Trino.Data.ADO.Server (no en Trino.Client, como sugiere el README del repo).
using Trino.Data.ADO.Server;

public class TrinoConnectionFactory
{
    private readonly TrinoOptions _options;
    public TrinoConnectionFactory(IOptions<TrinoOptions> options) => _options = options.Value;

    public TrinoConnection Create()
    {
        var properties = new TrinoConnectionProperties
        {
            Server = new Uri(_options.Server),
            Catalog = _options.Catalog,
            Schema = _options.Schema,
            User = _options.User,
        };

        return new TrinoConnection(properties);
    }
}
```

```csharp
// Infrastructure/Analytics/Repositories/TrinoAnalyticsQueryRepository.cs
using Trino.Data.ADO;
using Trino.Data.ADO.Server;

public class TrinoAnalyticsQueryRepository : IAnalyticsQueryRepository
{
    private readonly TrinoConnectionFactory _connectionFactory;

    public TrinoAnalyticsQueryRepository(TrinoConnectionFactory connectionFactory)
        => _connectionFactory = connectionFactory;

    public async Task<IReadOnlyList<ProductSalesSnapshot>> GetProductSalesHistoryAsync(
        int productId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        using var connection = _connectionFactory.Create();
        connection.Open();

        using var command = new TrinoCommand(connection, """
            SELECT product_id, snapshot_date, total_revenue, units_sold
            FROM product_sales_daily
            WHERE product_id = ? AND snapshot_date BETWEEN ? AND ?
            ORDER BY snapshot_date
            """);

        // NOTA (verificado en el spike): command.CreateParameter() duplica el parámetro
        // al agregarlo a Parameters ("expected N but found 2N"). Hay que instanciar
        // TrinoParameter directamente. Nunca interpolar valores en el SQL (inyección SQL).
        command.Parameters.Add(new TrinoParameter { Value = productId });
        command.Parameters.Add(new TrinoParameter { Value = from.ToDateTime(TimeOnly.MinValue) });
        command.Parameters.Add(new TrinoParameter { Value = to.ToDateTime(TimeOnly.MinValue) });

        var result = new List<ProductSalesSnapshot>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            // GetDateTime(i) de este cliente exige columnas TIMESTAMP y lanza
            // ArgumentException con columnas DATE (verificado en el spike);
            // se lee vía GetValue() + cast para columnas DATE.
            var snapshotDate = (DateTime)reader.GetValue(1);

            result.Add(new ProductSalesSnapshot(
                reader.GetInt32(0),
                DateOnly.FromDateTime(snapshotDate),
                reader.GetDecimal(2),
                reader.GetInt32(3)));
        }
        return result;
    }
}
```

> Código verificado end-to-end contra el stack local de la Fase 1 (MinIO + REST Catalog + Trino): el endpoint `GET /api/analytics/product-sales/{productId}/history` responde `200 OK` con datos reales leídos desde Iceberg. Detalle completo de los hallazgos del spike en [02-estado-ecosistema-dotnet.md](./02-estado-ecosistema-dotnet.md#231-actualización-tras-implementación-real-spike--fase-4-completados).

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
