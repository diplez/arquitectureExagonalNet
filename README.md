# ArquicExagonal — Hexagonal Architecture Template (.NET 10)

Template de arquitectura hexagonal (Ports & Adapters) en .NET 10, con Entity Framework Core + MySQL, pipeline MediatR, AutoMapper, FluentValidation, Serilog y servicio de email intercambiable. Pensado como base sólida y escalable para proyectos de largo plazo.

---

## Tabla de contenidos

- [Concepto de arquitectura hexagonal](#concepto-de-arquitectura-hexagonal)
- [Estructura del proyecto](#estructura-del-proyecto)
- [Flujo de una petición](#flujo-de-una-petición)
- [Requisitos previos](#requisitos-previos)
- [Configuración inicial](#configuración-inicial)
- [Ejecutar el proyecto](#ejecutar-el-proyecto)
- [Migraciones de base de datos](#migraciones-de-base-de-datos)
- [Analítica con Apache Iceberg](#analítica-con-apache-iceberg)
- [Tecnologías y paquetes](#tecnologías-y-paquetes)
- [Estándares de código](#estándares-de-código)
- [Cómo agregar un nuevo caso de uso](#cómo-agregar-un-nuevo-caso-de-uso)
- [Convención de commits](#convención-de-commits)
- [Variables de entorno y configuración](#variables-de-entorno-y-configuración)

---

## Concepto de arquitectura hexagonal

La arquitectura hexagonal (también llamada Ports & Adapters) coloca el **Dominio en el centro**. Todo lo externo — base de datos, email, HTTP, UI — se conecta a través de **puertos** (interfaces definidas por el dominio) y **adaptadores** (implementaciones concretas en infraestructura).

```
            ┌──────────────────────────────────────┐
[HTTP]  ──► │             API Layer                │
[Tests] ──► │         (Controllers, DI)            │
            │                                      │
            │   ┌──────────────────────────────┐   │
            │   │      Application Layer       │   │
            │   │  (Use Cases, MediatR CQRS)   │   │
            │   │                              │   │
            │   │   ┌──────────────────────┐   │   │
            │   │   │    Domain Layer      │   │   │  ← núcleo puro
            │   │   │ Entities, Interfaces │   │   │
            │   │   └──────────────────────┘   │   │
            │   └──────────────────────────────┘   │
            │                                      │
[MySQL] ◄── │         Infrastructure Layer         │
[Email] ◄── │  (EF Core, Repositories, Services)  │
            └──────────────────────────────────────┘
```

**Regla de dependencia** — las capas internas nunca conocen las externas:

| Capa           | Depende de        |
|----------------|-------------------|
| Domain         | Nadie             |
| Application    | Domain            |
| Infrastructure | Domain            |
| API            | Application       |

---

## Estructura del proyecto

```
ArquicExagonal/
├── ArquicExagonal.slnx
│
├── docker-compose.iceberg.yml               # Stack local: MinIO + REST Catalog + Trino (Iceberg)
├── infra/
│   └── trino/
│       └── iceberg.properties                # Catálogo Iceberg vía REST para Trino
│
├── Domain/                                  # Núcleo puro — sin paquetes externos
│   ├── Entities/
│   │   ├── BaseEntity.cs                    # Id + DomainEvents base
│   │   ├── Product.cs                       # Ejemplo de entidad
│   │   └── Analytics/
│   │       └── ProductSalesSnapshot.cs      # Proyección de solo lectura (lago Iceberg)
│   ├── Events/
│   │   └── IDomainEvent.cs
│   ├── Exceptions/
│   │   ├── DomainException.cs               # Reglas de negocio → 400
│   │   └── NotFoundException.cs             # Recurso no encontrado → 404
│   └── Interfaces/
│       ├── Repositories/
│       │   ├── IRepository.cs               # Contrato genérico de repositorio
│       │   ├── IUnitOfWork.cs               # Manejo de transacciones
│       │   ├── IProductRepository.cs        # Puerto específico de Product
│       │   └── Analytics/
│       │       └── IAnalyticsQueryRepository.cs  # Puerto de solo lectura hacia Iceberg
│       └── Services/
│           └── IEmailService.cs             # Puerto de salida para email
│
├── Application/                             # Casos de uso — solo depende de Domain
│   ├── Common/
│   │   └── Behaviors/
│   │       ├── LoggingBehavior.cs           # Paso 1 del pipeline MediatR
│   │       ├── ValidationBehavior.cs        # Paso 2 — FluentValidation automático
│   │       └── TransactionBehavior.cs       # Paso 3 — transacciones opt-in
│   ├── DTOs/
│   │   ├── ProductDto.cs
│   │   └── Analytics/
│   │       └── ProductSalesReportDto.cs
│   ├── Mappings/
│   │   ├── ProductMappingProfile.cs         # Perfil AutoMapper
│   │   └── Analytics/
│   │       └── ProductSalesMappingProfile.cs
│   ├── UseCases/
│   │   ├── Products/
│   │   │   ├── Commands/
│   │   │   │   └── CreateProduct/
│   │   │   │       ├── CreateProductCommand.cs
│   │   │   │       ├── CreateProductCommandHandler.cs
│   │   │   │       └── CreateProductCommandValidator.cs
│   │   │   └── Queries/
│   │   │       ├── GetProductById/
│   │   │       │   ├── GetProductByIdQuery.cs
│   │   │       │   └── GetProductByIdQueryHandler.cs
│   │   │       └── GetAllProducts/
│   │   │           ├── GetAllProductsQuery.cs
│   │   │           └── GetAllProductsQueryHandler.cs
│   │   └── Analytics/
│   │       └── Queries/
│   │           └── GetProductSalesHistory/      # Solo lectura, sin ITransactionalRequest
│   │               ├── GetProductSalesHistoryQuery.cs
│   │               ├── GetProductSalesHistoryQueryValidator.cs
│   │               └── GetProductSalesHistoryQueryHandler.cs
│   └── DependencyInjection/
│       └── ApplicationExtensions.cs
│
├── Infrastructure/                          # Adaptadores externos
│   ├── Persistence/
│   │   ├── Context/
│   │   │   └── AppDbContext.cs
│   │   ├── Configurations/
│   │   │   └── ProductConfiguration.cs      # IEntityTypeConfiguration<T>
│   │   ├── Migrations/                      # Generadas por EF CLI
│   │   ├── Repositories/
│   │   │   ├── BaseRepository.cs            # Implementación genérica de IRepository<T>
│   │   │   └── ProductRepository.cs
│   │   └── UnitOfWork/
│   │       └── UnitOfWork.cs
│   ├── Analytics/
│   │   ├── Trino/
│   │   │   ├── TrinoOptions.cs
│   │   │   └── TrinoConnectionFactory.cs
│   │   └── Repositories/
│   │       └── TrinoAnalyticsQueryRepository.cs  # Adaptador Iceberg vía Trino
│   ├── Services/
│   │   └── Email/
│   │       └── SmtpEmailService.cs          # Adaptador SMTP de IEmailService
│   └── DependencyInjection/
│       └── InfrastructureExtensions.cs
│
└── ArquicExagonal/                          # Capa API (presentación)
    ├── Controllers/
    │   ├── ProductsController.cs
    │   └── ProductSalesController.cs        # Analítica (Iceberg vía Trino)
    ├── Middleware/
    │   └── ExceptionMiddleware.cs           # Manejo global → RFC 7807 ProblemDetails
    ├── Program.cs                           # Bootstrap limpio
    ├── appsettings.json
    └── appsettings.Development.json
```

---

## Flujo de una petición

```
POST /api/products
       │
       ▼
ProductsController.Create()
       │  IMediator.Send(CreateProductCommand)
       ▼
LoggingBehavior          ← registra entrada
       │
ValidationBehavior       ← ejecuta FluentValidation; lanza si inválido
       │
TransactionBehavior      ← abre transacción DB (solo en ITransactionalRequest)
       │
CreateProductCommandHandler
       │  Product.Create()     ← lógica de dominio
       │  IProductRepository.AddAsync()
       │  IUnitOfWork.SaveChangesAsync()
       │  IMapper.Map<ProductDto>()
       ▼
201 Created  { id, name, price, stock, isActive }
```

En caso de error, `ExceptionMiddleware` intercepta y devuelve `ProblemDetails` con el HTTP status correcto.

---

## Requisitos previos

| Herramienta       | Versión mínima |
|-------------------|----------------|
| .NET SDK          | 10.0           |
| MySQL             | 8.0            |
| dotnet-ef (CLI)   | 9.x            |

Instalar EF CLI globalmente:

```bash
dotnet tool install --global dotnet-ef
```

---

## Configuración inicial

1. Clona el repositorio:

```bash
git clone https://github.com/diplez/arquitectureExagonalNet.git
cd arquitectureExagonalNet
```

2. Copia y edita el archivo de configuración de desarrollo:

```bash
cp ArquicExagonal/appsettings.json ArquicExagonal/appsettings.Development.json
```

3. Actualiza la connection string en `appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=3306;Database=ArquicExagonalDb_Dev;User=root;Password=TU_PASSWORD;"
  }
}
```

4. Restaura los paquetes:

```bash
dotnet restore
```

---

## Ejecutar el proyecto

```bash
dotnet run --project ArquicExagonal
```

La API queda disponible en `http://localhost:5205`.  
Documentación interactiva (Scalar UI): `http://localhost:5205/scalar/v1`

---

## Migraciones de base de datos

Siempre ejecutar desde la raíz de la solución:

```bash
# Crear una nueva migración
dotnet ef migrations add NombreDeLaMigracion \
  --project Infrastructure \
  --startup-project ArquicExagonal

# Aplicar migraciones pendientes
dotnet ef database update \
  --project Infrastructure \
  --startup-project ArquicExagonal

# Revertir última migración
dotnet ef migrations remove \
  --project Infrastructure \
  --startup-project ArquicExagonal
```

---

## Analítica con Apache Iceberg

El proyecto incluye un contexto adicional de solo lectura (`Analytics`) que consulta un lago de datos [Apache Iceberg](https://iceberg.apache.org/) a través de [Trino](https://trino.io/), independiente del dominio transaccional (`Product`/MySQL). Sirve como ejemplo de cómo agregar un puerto de salida "de solo lectura" sin acoplar `Domain`/`Application` al motor de consulta.

Plan de investigación e implementación completo, con hallazgos reales de la librería cliente: [`docs/apache-iceberg/`](./docs/apache-iceberg/README.md).

### Levantar el stack de Iceberg localmente

```bash
docker compose -f docker-compose.iceberg.yml up -d
```

Esto levanta MinIO (S3), el REST Catalog de Iceberg y Trino (`localhost:8080`). Para crear la tabla de ejemplo y datos sintéticos, ver la consola `trino` embebida en [docs/apache-iceberg/04-infraestructura-local.md](./docs/apache-iceberg/04-infraestructura-local.md).

### Endpoint de ejemplo

```
GET /api/analytics/product-sales/{productId}/history?from=2026-09-01&to=2026-09-30
```

Requiere la sección `Analytics:Trino` en `appsettings.json` (host, catálogo, schema de Trino) y el stack de Docker corriendo.

---

## Tecnologías y paquetes

| Paquete                                    | Capa           | Propósito                              |
|--------------------------------------------|----------------|----------------------------------------|
| `MediatR`                                  | Application    | CQRS — desacopla handlers de controllers |
| `AutoMapper`                               | Application    | Mapeo Domain → DTO                     |
| `FluentValidation`                         | Application    | Validaciones declarativas por Command  |
| `Pomelo.EntityFrameworkCore.MySql`         | Infrastructure | ORM para MySQL                         |
| `MailKit`                                  | Infrastructure | Envío de email vía SMTP                |
| `Polly`                                    | Infrastructure | Retry policies en EF Core              |
| `Trino.Client.ADO`                         | Infrastructure | Cliente ADO.NET para consultar Iceberg vía Trino (Analytics) |
| `Serilog.AspNetCore`                       | API            | Logging estructurado                   |
| `Scalar.AspNetCore`                        | API            | UI de documentación OpenAPI            |
| `Microsoft.AspNetCore.OpenApi`             | API            | Generación de spec OpenAPI nativa      |

---

## Estándares de código

### Idioma del código

Todo el código debe estar escrito en **un solo idioma**: español o inglés. Está **estrictamente prohibido** mezclar ambos idiomas en nombres de clases, métodos, propiedades, variables o cualquier otro identificador.

```csharp
// Correcto — todo en inglés
public class OrderRepository
{
    private readonly AppDbContext _context;

    public async Task<Order?> GetByIdAsync(int id) { ... }
}

// Correcto — todo en español
public class RepositorioPedido
{
    private readonly AppDbContext _contexto;

    public async Task<Pedido?> ObtenerPorIdAsync(int id) { ... }
}

// INCORRECTO — mezcla de idiomas prohibida
public class OrderRepositorio          // ❌ Order (inglés) + Repositorio (español)
{
    private readonly AppDbContext _contexto;  // ❌ campo en español, clase en inglés

    public async Task<Pedido?> GetByIdAsync(int id) { ... }  // ❌ Pedido + GetById mezclados
}
```

> La elección del idioma queda a criterio del equipo, pero debe ser consistente en todo el proyecto. Una vez elegido, no se cambia.

---

### Nomenclatura general

| Elemento                        | Convención       | Ejemplo                            |
|---------------------------------|------------------|------------------------------------|
| Clases, Records, Structs        | `PascalCase`     | `ProductRepository`, `EmailMessage`|
| Interfaces                      | `IPascalCase`    | `IProductRepository`, `IUnitOfWork`|
| Métodos públicos                | `PascalCase`     | `GetByIdAsync`, `SaveChangesAsync` |
| Métodos privados                | `PascalCase`     | `HandleExceptionAsync`             |
| Propiedades públicas            | `PascalCase`     | `Id`, `Name`, `IsActive`           |
| Campos privados                 | `_camelCase`     | `_context`, `_mediator`, `_logger` |
| Variables locales               | `camelCase`      | `product`, `connectionString`      |
| Parámetros de método            | `camelCase`      | `cancellationToken`, `request`     |
| Constantes                      | `PascalCase`     | `SectionName`, `DefaultTimeout`    |
| Enums y sus valores             | `PascalCase`     | `OrderStatus.Pending`              |
| Archivos                        | `PascalCase`     | `ProductRepository.cs`             |
| Proyectos y namespaces          | `PascalCase`     | `ArquicExagonal.Domain.Entities`   |

### Archivos y carpetas

- Un archivo por clase/interfaz/record. El nombre del archivo siempre coincide con el nombre del tipo.
- Las carpetas siguen la misma jerarquía que los namespaces.
- Los archivos de configuración EF se llaman igual que la entidad: `ProductConfiguration.cs`.
- Los handlers se nombran `{Acción}{Entidad}CommandHandler.cs` o `{Acción}{Entidad}QueryHandler.cs`.

### Entidades de dominio

- Constructores privados + factory method estático `Create(...)`.
- Propiedades con `private set` — mutación solo a través de métodos de la entidad.
- Las reglas de negocio lanzan `DomainException`, nunca retornan `bool`.

```csharp
// Correcto
public static Product Create(string name, decimal price)
{
    if (string.IsNullOrWhiteSpace(name))
        throw new DomainException("Name is required.");
    return new Product { Name = name, Price = price };
}

// Incorrecto — no poner lógica de negocio fuera de la entidad
product.Name = request.Name;
```

### Commands y Queries

- Los **Commands** modifican estado y siempre son `ITransactionalRequest` si persisten datos.
- Las **Queries** son de solo lectura; nunca modifican estado.
- Cada command/query tiene su propio validator en el mismo directorio.
- Los records se prefieren a las clases para commands y queries.

```csharp
// Command con transacción automática
public record CreateProductCommand(string Name, decimal Price)
    : IRequest<ProductDto>, ITransactionalRequest;

// Query de solo lectura
public record GetProductByIdQuery(int Id) : IRequest<ProductDto>;
```

### DTOs

- Siempre `record` inmutable.
- Sufijo `Dto` para respuestas: `ProductDto`.
- Sufijo `Request` o el nombre del command para entradas: `CreateProductCommand`.
- Sin lógica de negocio ni validaciones (esas van en el Validator).

### Repositorios

- Los repositorios solo encapsulan acceso a datos, sin lógica de negocio.
- Usar `AsNoTracking()` en todas las queries de solo lectura.
- Los repositorios específicos extienden `BaseRepository<T>` y su interfaz extiende `IRepository<T>`.

### Configuraciones EF Core

- Nunca usar atributos `[Column]`, `[Required]` en las entidades — toda configuración en `IEntityTypeConfiguration<T>`.
- Un archivo de configuración por entidad.
- Siempre especificar precisión en decimales: `HasPrecision(18, 2)`.

### Inyección de dependencias

- Registrar en el método `AddInfrastructure` o `AddApplication` correspondiente.
- Nunca hacer `new` de servicios dentro de handlers o controllers — siempre por constructor.
- Usar `Scoped` para repositorios y `UnitOfWork`, `Singleton` para configuraciones inmutables.

### Logging

- Usar siempre `ILogger<T>` inyectado, nunca `Console.WriteLine`.
- Mensajes en inglés, con parámetros estructurados: `_logger.LogInformation("Product {Id} created", product.Id)`.
- No loguear información sensible (passwords, tokens, datos personales).

### Async/Await

- Todos los métodos que acceden a IO deben ser `async Task<T>`.
- Siempre propagar `CancellationToken ct` como último parámetro con valor por defecto `= default`.
- No usar `.Result` ni `.Wait()` — siempre `await`.

### Manejo de errores

- Solo lanzar excepciones del dominio: `DomainException`, `NotFoundException`.
- El `ExceptionMiddleware` las convierte automáticamente a `ProblemDetails`.
- No usar `try/catch` en los handlers salvo para casos muy específicos.

---

## Cómo agregar un nuevo caso de uso

Ejemplo: agregar la entidad `Order`.

### 1. Domain — Entidad e interfaz del repositorio

```csharp
// Domain/Entities/Order.cs
public class Order : BaseEntity
{
    public string CustomerName { get; private set; } = string.Empty;

    private Order() { }

    public static Order Create(string customerName)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            throw new DomainException("Customer name is required.");
        return new Order { CustomerName = customerName };
    }
}
```

```csharp
// Domain/Interfaces/Repositories/IOrderRepository.cs
public interface IOrderRepository : IRepository<Order> { }
```

### 2. Application — DTO, Command, Validator, Handler, Mapping

```csharp
// Application/DTOs/OrderDto.cs
public record OrderDto(int Id, string CustomerName);

// Application/UseCases/Orders/Commands/CreateOrder/CreateOrderCommand.cs
public record CreateOrderCommand(string CustomerName)
    : IRequest<OrderDto>, ITransactionalRequest;

// Application/UseCases/Orders/Commands/CreateOrder/CreateOrderCommandValidator.cs
public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.CustomerName).NotEmpty().MaximumLength(200);
    }
}

// Application/UseCases/Orders/Commands/CreateOrder/CreateOrderCommandHandler.cs
public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, OrderDto>
{
    // ... inyectar IOrderRepository, IUnitOfWork, IMapper
}

// Application/Mappings/OrderMappingProfile.cs
public class OrderMappingProfile : Profile
{
    public OrderMappingProfile() => CreateMap<Order, OrderDto>();
}
```

### 3. Infrastructure — Configuración EF y repositorio

```csharp
// Infrastructure/Persistence/Configurations/OrderConfiguration.cs
public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CustomerName).IsRequired().HasMaxLength(200);
        builder.ToTable("Orders");
    }
}

// Infrastructure/Persistence/Repositories/OrderRepository.cs
public class OrderRepository : BaseRepository<Order>, IOrderRepository
{
    public OrderRepository(AppDbContext context) : base(context) { }
}
```

Registrar en `InfrastructureExtensions.cs`:

```csharp
services.AddScoped<IOrderRepository, OrderRepository>();
```

### 4. API — Controller

```csharp
// ArquicExagonal/Controllers/OrdersController.cs
[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IMediator _mediator;
    public OrdersController(IMediator mediator) => _mediator = mediator;

    [HttpPost]
    public async Task<ActionResult<OrderDto>> Create(
        [FromBody] CreateOrderCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }
}
```

### 5. Migración

```bash
dotnet ef migrations add AddOrdersTable \
  --project Infrastructure \
  --startup-project ArquicExagonal

dotnet ef database update \
  --project Infrastructure \
  --startup-project ArquicExagonal
```

---

## Convención de commits

Todos los commits deben seguir el formato **Conventional Commits**:

```
<tipo>: texto descriptivo corto

CAMBIOS:
       - descripcion cambio 1
       - descripcion cambio 2
```

### Tipos permitidos

| Tipo       | Cuándo usarlo                                                  |
|------------|----------------------------------------------------------------|
| `feat`     | Nueva funcionalidad o caso de uso                              |
| `fix`      | Corrección de un bug                                           |
| `refactor` | Cambio de código que no agrega funcionalidad ni corrige un bug |
| `chore`    | Tareas de mantenimiento: dependencias, configuración, scripts  |
| `docs`     | Cambios exclusivamente en documentación                        |
| `test`     | Añadir o corregir tests                                        |
| `perf`     | Mejora de rendimiento                                          |
| `style`    | Formato, espaciado, orden de imports — sin cambio de lógica    |

### Ejemplos

```
feat: agregar caso de uso CreateOrder

CAMBIOS:
       - Entidad Order con factory method Create
       - Command CreateOrderCommand con su validator
       - Handler CreateOrderCommandHandler
       - Repositorio OrderRepository registrado en DI
```

```
fix: corregir transaccion no revertida en error de dominio

CAMBIOS:
       - TransactionBehavior ahora llama RollbackTransactionAsync en el catch
```

```
chore: actualizar Pomelo.EntityFrameworkCore.MySql a 9.0.1

CAMBIOS:
       - Bump de version en Infrastructure.csproj
```

### Reglas

- El texto descriptivo corto va en **minúsculas** y sin punto final.
- Máximo **72 caracteres** en la primera línea.
- La sección `CAMBIOS:` es **obligatoria** — cada ítem describe qué archivo o componente cambió y por qué.
- Un commit = un propósito. No mezclar feat + fix en el mismo commit.

---

## Variables de entorno y configuración

| Sección                          | Clave                                      | Descripción                          |
|----------------------------------|--------------------------------------------|--------------------------------------|
| `ConnectionStrings`              | `DefaultConnection`                        | MySQL connection string              |
| `Email`                          | `Host`, `Port`, `User`, `Password`         | Servidor SMTP                        |
| `Email`                          | `FromName`, `FromAddress`                  | Remitente de emails                  |
| `Jwt`                            | `Issuer`, `Audience`, `SecretKey`          | Configuración de tokens JWT          |
| `Jwt`                            | `ExpiryMinutes`                            | Duración del token en minutos        |
| `Cors`                           | `AllowedOrigins`                           | Orígenes permitidos (array)          |
| `Analytics:Trino`                | `Server`, `Catalog`, `Schema`, `User`      | Conexión a Trino para consultar Iceberg |
| `Serilog`                        | `MinimumLevel`                             | Nivel mínimo de logging              |

Las configuraciones sensibles (`Password`, `SecretKey`) deben ser provistas vía variables de entorno o secrets manager en producción — **nunca** hardcodeadas en el repositorio.

```bash
# Ejemplo con dotnet user-secrets (desarrollo local)
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=...;Password=secret;" \
  --project ArquicExagonal

dotnet user-secrets set "Email:Password" "smtp-password" \
  --project ArquicExagonal
```

---

## Repositorio

```
https://github.com/diplez/arquitectureExagonalNet.git
```
