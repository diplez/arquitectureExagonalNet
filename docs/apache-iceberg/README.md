# Apache Iceberg en ArquicExagonal — Plan de Investigación e Implementación

> Estado: **En implementación**. Fases 1, 3 y 4 completadas y verificadas end-to-end (2026-09-08): infraestructura local (MinIO + REST Catalog + Trino), spike del cliente .NET y el feature real (`GET /api/analytics/product-sales/{productId}/history`) funcionando contra datos reales de Iceberg. Pendientes: Fase 0 (validación formal de negocio — se avanzó igual a pedido explícito), Fase 2 (ingesta real desde MySQL), Fase 5-7 (tests, observabilidad, producción). Ver [05-plan-implementacion-fases.md](./05-plan-implementacion-fases.md) para el detalle actualizado.
> Fecha: 2026-09-08

## Índice

1. [01-que-es-y-por-que.md](./01-que-es-y-por-que.md) — Qué es Apache Iceberg, qué problema resuelve y si aplica a este proyecto.
2. [02-estado-ecosistema-dotnet.md](./02-estado-ecosistema-dotnet.md) — Investigación del soporte real de Iceberg en .NET/C# (2026).
3. [03-arquitectura-propuesta.md](./03-arquitectura-propuesta.md) — Cómo encaja Iceberg en la arquitectura hexagonal existente, sin romper la regla de dependencia.
4. [04-infraestructura-local.md](./04-infraestructura-local.md) — `docker-compose` para levantar el stack completo en desarrollo (MinIO + REST Catalog + Trino).
5. [05-plan-implementacion-fases.md](./05-plan-implementacion-fases.md) — Roadmap por fases, con entregables y criterios de salida por fase.
6. [06-paquetes-y-dependencias.md](./06-paquetes-y-dependencias.md) — Paquetes NuGet e imágenes de infraestructura nuevas.
7. [07-riesgos-alternativas-y-datos.md](./07-riesgos-alternativas-y-datos.md) — Riesgos, alternativas más simples y buenas prácticas de manejo de datos sensibles.
8. [08-checklist-siguientes-pasos.md](./08-checklist-siguientes-pasos.md) — Checklist accionable para arrancar.

## Resumen ejecutivo

**Apache Iceberg no es un motor de base de datos ni un reemplazo de MySQL.** Es un *formato de tabla* para archivos analíticos (Parquet/ORC/Avro) que viven en almacenamiento de objetos (S3, MinIO, ADLS, GCS). Aporta transacciones ACID, *schema evolution*, *time travel* y *partition evolution* sobre datos "de lago", pero **no tiene motor de ejecución propio**: siempre se consulta a través de un motor externo (Trino, Spark, Dremio, Flink, DuckDB, Snowflake, Athena, etc.) y un *catálogo* (REST Catalog, AWS Glue, Nessie, Polaris, Unity Catalog).

**Punto clave para este proyecto:** hoy en día **no existe un SDK/cliente nativo en .NET** que lea o escriba archivos Iceberg directamente (no hay equivalente al `pyiceberg` de Python o al `iceberg-java`). El camino viable en .NET es **hablar con un motor de consulta vía red** (recomendado: **Trino**, usando el cliente oficial [`trino-csharp-client`](https://github.com/trinodb/trino-csharp-client) con envoltura ADO.NET). Ver detalle en [02-estado-ecosistema-dotnet.md](./02-estado-ecosistema-dotnet.md).

**Recomendación:** antes de construir esto, confirmar que el caso de uso es real (analítica/reporting sobre grandes volúmenes, *time travel*, múltiples motores de consulta compartiendo datos). Si el objetivo es solo generar reportes sobre los datos transaccionales actuales, alternativas como réplicas de lectura MySQL, vistas materializadas o ClickHouse son mucho más simples y baratas operativamente. Detalle de esta discusión en [07-riesgos-alternativas-y-datos.md](./07-riesgos-alternativas-y-datos.md).

Si se decide seguir adelante, la propuesta arquitectónica ([03-arquitectura-propuesta.md](./03-arquitectura-propuesta.md)) agrega Iceberg como un **nuevo contexto delimitado de solo lectura ("Analytics/Reporting")**, conectado mediante un **puerto de salida nuevo** (`IAnalyticsQueryRepository`) implementado por un **adaptador Trino** en `Infrastructure`. El dominio transaccional actual (`Product`, etc.) **no se modifica**; los datos llegan al lago vía un pipeline de CDC (Debezium → Kafka → Iceberg Sink Connector) que corre fuera del proceso .NET.
