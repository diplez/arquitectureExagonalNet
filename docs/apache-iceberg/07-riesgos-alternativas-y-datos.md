# 7. Riesgos, alternativas más simples y consideraciones sobre datos sensibles

## 7.1 Riesgos de este enfoque

| Riesgo | Impacto | Mitigación |
|---|---|---|
| **Complejidad operativa alta** para el volumen de datos actual del proyecto (solo `Product` por ahora). | Se suma infraestructura (object storage, catálogo, Trino, posiblemente Kafka) para un problema que quizás no existe todavía. | Fase 0: validar el caso de uso real y el volumen antes de construir nada (ver [05](./05-plan-implementacion-fases.md)). |
| **`trino-csharp-client` es pre-1.0.** | Posibles cambios breaking, bugs no documentados, soporte limitado de tipos/parametrización. | Aislar completamente detrás de `IAnalyticsQueryRepository` (puerto de dominio) para poder reemplazarlo sin tocar `Application`/`Domain`. |
| **No hay SDK Iceberg nativo en .NET.** | Dependencia dura de un motor externo (Trino) para cualquier operación, incluso simples. | Aceptado como parte del diseño; documentado en [02](./02-estado-ecosistema-dotnet.md). |
| **Doble fuente de verdad** (MySQL transaccional + Iceberg analítico) con posible desfase (lag de CDC o de batch). | Reportes "casi en tiempo real" pero no exactos al segundo; riesgo de confusión si no se comunica el SLA de frescura. | Exponer explícitamente en la API/documentación el timestamp del último snapshot consultado. |
| **Costo operativo de mantenimiento del lago** (compactación de archivos pequeños, expiración de snapshots, gestión de un clúster Trino). | Sin mantenimiento, Iceberg degrada en performance (archivos pequeños) y en costo de almacenamiento (snapshots viejos sin expirar). | Automatizar `expire_snapshots` y `rewrite_data_files` desde el inicio (Fase 7). |
| **Requiere un owner operativo de infraestructura de datos**, que puede no existir en un equipo pequeño enfocado en la API. | El feature puede volverse difícil de mantener si nadie es dueño de Trino/Kafka en producción. | Definir explícitamente quién opera esto antes de llevarlo a producción (Fase 7). |

## 7.2 Alternativas más simples (si el objetivo real es "hacer reportes")

Antes de comprometerse con todo este stack, vale la pena comparar contra opciones mucho más baratas de implementar y operar:

| Alternativa | Cuándo tiene sentido en vez de Iceberg |
|---|---|
| **Réplica de lectura de MySQL** (read replica) + queries directas o vistas. | Volumen moderado, un solo motor de consulta (SQL sobre MySQL), no se necesita *time travel* ni compartir el dato con otros motores/equipos. |
| **Vistas materializadas / tablas de resumen en la misma MySQL** (ej. `product_sales_daily` como tabla normal, poblada por un job). | Igual que arriba, pero además se quiere evitar tocar infraestructura nueva; es literalmente el mismo modelo de datos del ejemplo en este plan, sin Iceberg/Trino. |
| **ClickHouse / DuckDB embebido / Postgres + TimescaleDB** | Se necesita analítica rápida sobre volúmenes medianos-grandes, pero **no** se necesita compartir el dato crudo con múltiples motores externos ni *time travel* de nivel archivo. Mucho menor costo operativo que un lakehouse completo. |
| **Exportar a un Data Warehouse gestionado** (BigQuery, Snowflake, Redshift) vía ETL simple. | El objetivo es BI/reporting para negocio, con soporte de herramientas tipo Power BI/Looker, y se prefiere no operar infraestructura propia. |
| **Apache Iceberg (este plan)** | Ya existe o se anticipa: (a) volumen grande y creciente, (b) necesidad real de que **varios motores/equipos** consuman el mismo dato sin duplicarlo, (c) necesidad de *time travel*/auditoría a nivel de archivo, o (d) ya hay un ecosistema Spark/Trino/Flink en la organización. |

**Regla práctica:** si la respuesta a "¿quién más, aparte de esta API, va a consultar estos datos?" es "nadie, por ahora", probablemente **no** conviene Iceberg todavía — conviene una tabla de resumen en la propia MySQL o una réplica de lectura, y revisar esta decisión cuando el volumen o los consumidores crezcan.

## 7.3 Consideraciones sobre datos sensibles al construir el lago

Independientemente del marco normativo aplicable (que no es parte de este análisis técnico), son buenas prácticas de ingeniería a aplicar si las tablas fuente contienen datos de clientes/usuarios:

- **Minimización**: llevar al lago solo las columnas necesarias para el caso de uso analítico (evitar `SELECT *` al definir el pipeline de ingesta). En el ejemplo de este plan, `product_sales_daily` es intencionalmente un agregado (sin datos de clientes individuales).
- **Anonimización/seudonimización** de identificadores de usuario si el reporting no necesita el dato identificable (ej. hash de `customer_id` en vez del dato original, si no se requiere trazabilidad 1:1).
- **Control de acceso separado**: el catálogo/Trino del lago debería tener su propio modelo de permisos (roles de lectura por schema/tabla), no asumir que "quien tiene acceso a la API tiene acceso al lago completo".
- **Nunca usar datos productivos reales en ambientes de desarrollo/testing** del stack de Iceberg (ver Fase 1 y Fase 5 del plan de implementación) — usar siempre datos sintéticos.
- **Gestión de secretos**: credenciales de S3/MinIO y tokens de Trino no deben quedar en `appsettings.json` versionado; usar el mismo mecanismo de secretos que ya use (o vaya a usar) el resto del proyecto para MySQL/JWT.
- **Retención**: definir cuánto tiempo se conservan snapshots históricos (el *time travel* de Iceberg conserva versiones antiguas indefinidamente si no se expiran explícitamente vía `expire_snapshots`), y alinear esa retención con la política de datos que defina el equipo/negocio.

Esto queda como checklist de buenas prácticas a validar con quien defina la política de datos del proyecto (Fase 0), no como una obligación legal asumida por este documento.
