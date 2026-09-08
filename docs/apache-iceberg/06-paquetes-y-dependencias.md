# 6. Paquetes NuGet e infraestructura nuevos

## 6.1 Paquetes NuGet (proyecto `Infrastructure`)

| Paquete (NuGet.org) | Versión instalada | Propósito |
|---|---|---|
| `Trino.Client.ADO` | 1.0.11 | Wrapper ADO.NET (`TrinoConnection`, `TrinoCommand`, `TrinoDataReader`) — namespace real `Trino.Data.ADO` / `Trino.Data.ADO.Server`. **Este es el paquete a instalar directamente.** |
| `Trino.Client.CSharp` | 0.0.11 (dependencia transitiva) | SDK base (protocolo de statements, autenticación, tipos) — namespace `Trino.Client`. Se instala solo al instalar `Trino.Client.ADO`, no hace falta referenciarlo a mano. |
| `Polly` | 8.5.2 (ya presente) | Reutilizar para reintentos/circuit breaker en las llamadas a Trino (pendiente, Fase 6). |

**Confirmado en este proyecto** (`Infrastructure/ArquicExagonal.Infrastructure.csproj`):
```xml
<PackageReference Include="Trino.Client.ADO" Version="1.0.11" />
```

> Importante: los nombres `Trino.Client` / `Trino.Data.ADO` que usa el README del repo [`trinodb/trino-csharp-client`](https://github.com/trinodb/trino-csharp-client) **no son los IDs publicados en NuGet.org** — ahí están como `Trino.Client.CSharp` y `Trino.Client.ADO` (owner `pankajsharma0508`). También existe un fork mantenido por la comunidad (`Trino.Core` / `Trino.Ado`, owner `PaulHatcherian`) como alternativa si el paquete usado aquí deja de mantenerse. Ver hallazgos completos de API real (namespaces, parametrización, bug de columnas `DATE`) en [02-estado-ecosistema-dotnet.md](./02-estado-ecosistema-dotnet.md#231-actualización-tras-implementación-real-spike--fase-4-completados).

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
