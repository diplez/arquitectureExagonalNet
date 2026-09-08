# 6. Paquetes NuGet e infraestructura nuevos

## 6.1 Paquetes NuGet (proyecto `Infrastructure`)

| Paquete | Propósito |
|---|---|
| `Trino.Client` | SDK base del cliente C# de Trino (conexión, autenticación, ejecución de queries). |
| `Trino.Data.ADO` | Wrapper ADO.NET (`DbConnection`, `DbCommand`, `IDataReader`) sobre `Trino.Client`. |
| `Trino.Client.Auth` (opcional) | Proveedores de autenticación adicionales (JWT, OAuth2, Kerberos) si el Trino de destino lo requiere. |
| `Polly` | Ya es dependencia del proyecto — reutilizar para reintentos/circuit breaker en las llamadas a Trino. |
| `Microsoft.Extensions.Options.DataAnnotations` | Ya usado para `IValidateOptions<T>` — reutilizar para validar `TrinoOptions` al arranque. |

> Nota: como `trino-csharp-client` aún no publica en NuGet.org de forma oficial en algunas versiones, verificar en el momento de implementar si requiere compilar desde fuente (`nuget pack` local) o si ya hay feed oficial disponible. Documentar la fuente exacta usada en este mismo archivo cuando se resuelva.

## 6.2 Paquetes NuGet (proyecto `Domain`)

Ninguno — el puerto (`IAnalyticsQueryRepository`) sigue siendo solo BCL, igual que el resto del `Domain`.

## 6.3 Paquetes NuGet (proyecto `Application`)

Ninguno nuevo — reutiliza `MediatR`, `AutoMapper`, `FluentValidation` ya presentes.

## 6.4 Infraestructura (no-NuGet)

| Componente | Imagen/versión sugerida | Rol |
|---|---|---|
| MinIO | `minio/minio:latest` (dev) | Almacenamiento de objetos S3-compatible para archivos Parquet. |
| MinIO Client | `minio/mc:latest` | Bootstrap del bucket `warehouse` en dev. |
| Iceberg REST Catalog | `apache/iceberg-rest-fixture:latest` (dev) / AWS Glue, Nessie o Polaris (prod) | Catálogo de metadatos de tablas Iceberg. |
| Trino | `trinodb/trino:latest` | Motor de consulta SQL sobre Iceberg (y opcionalmente MySQL federado). |
| Kafka/Redpanda + Kafka Connect | según Fase 2 opción B | Pipeline de CDC MySQL → Iceberg. |
| Debezium MySQL connector | plugin de Kafka Connect | Captura de cambios del binlog de MySQL. |
| Iceberg Kafka Connect Sink | plugin oficial `apache/iceberg` | Escritura de eventos CDC como filas Iceberg. |

## 6.5 Herramientas de testing

| Herramienta | Propósito |
|---|---|
| [Testcontainers for .NET](https://dotnet.testcontainers.org/) | Orquestar MinIO + REST Catalog + Trino como contenedores efímeros en tests de integración/CI. |
