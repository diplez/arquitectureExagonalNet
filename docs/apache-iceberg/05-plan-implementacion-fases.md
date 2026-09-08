# 5. Plan de implementación por fases

Cada fase tiene un objetivo, entregables concretos y un **criterio de salida** (qué debe ser verdad para pasar a la siguiente). Pensado para poder detenerse después de cualquier fase con valor entregado, no todo-o-nada.

---

## Fase 0 — Validación de necesidad y decisiones de diseño

**Objetivo:** confirmar que Iceberg es la herramienta correcta antes de invertir tiempo de infraestructura.

- [ ] Confirmar con el/los interesados el caso de uso concreto (reporting histórico, exportación a partners, data science, auditoría) y el volumen de datos esperado.
- [ ] Decidir catálogo: REST Catalog standalone (dev) vs. AWS Glue Catalog (si el destino de producción es AWS) vs. Nessie (si se quiere versionado tipo Git de la data) vs. Apache Polaris.
- [ ] Decidir almacenamiento: MinIO (dev/on-prem) vs. S3/ADLS/GCS (producción).
- [ ] Decidir motor de consulta: Trino (recomendado, ver [02](./02-estado-ecosistema-dotnet.md)) vs. Dremio vs. servicio gestionado (Athena, Starburst Galaxy).
- [ ] Revisar con el equipo de datos/seguridad si existen columnas sensibles (datos personales, económicos, etc.) en las tablas fuente que se planean llevar al lago. Definir política de anonimización antes de habilitar cualquier ingesta (ver [07](./07-riesgos-alternativas-y-datos.md)).

**Criterio de salida:** documento corto (puede ser un ADR) con las 4 decisiones tomadas y el caso de uso concreto a resolver primero.

---

## Fase 1 — Infraestructura local de desarrollo ✅ COMPLETADA (2026-09-08)

**Objetivo:** tener MinIO + REST Catalog + Trino corriendo localmente y verificado manualmente por SQL.

- [x] Agregar `docker-compose.iceberg.yml` e `infra/trino/iceberg.properties` (contenido en [04-infraestructura-local.md](./04-infraestructura-local.md)) — creados en la raíz del repo, sin cambios respecto al plan.
- [x] Crear schema y tabla Iceberg de prueba, insertar datos de ejemplo (**sintéticos, nunca datos reales/productivos** — ver Fase 0, punto de PII). Tabla `iceberg.sales.product_sales_daily` con 2 filas de prueba.
- [x] Verificar `SELECT`, `INSERT`, y una consulta con `FOR TIMESTAMP AS OF` (time travel) desde la consola `trino` embebida — confirmado: insertando las 2 filas en INSERTs separados, el time travel a un timestamp intermedio devuelve solo la primera fila.
- [x] Documentar ajustes reales — ninguno necesario, el compose funcionó tal cual estaba planeado.

**Criterio de salida:** ✅ cumplido. `docker compose -f docker-compose.iceberg.yml up -d` levanta los 3 servicios (`healthy`) sin pasos manuales adicionales.

---

## Fase 2 — Ingesta de datos al lago (elegir una)

**Objetivo:** tener datos reales (o representativos) en las tablas Iceberg, sin que el proceso .NET de la API asuma esa responsabilidad.

### Opción A (recomendada para MVP): batch periódico vía Trino federated query

- [ ] Agregar el conector MySQL a Trino (`connector.name=mysql`) apuntando a la base actual (usuario de solo lectura dedicado, nunca el usuario de la app).
- [ ] Crear un job (script SQL programado por cron/Task Scheduler, o un `IHostedService`/consola .NET separada que solo dispara el SQL vía el mismo cliente Trino) que ejecute periódicamente:
  ```sql
  INSERT INTO iceberg.sales.product_sales_daily
  SELECT product_id, CURRENT_DATE, SUM(amount), COUNT(*)
  FROM mysql.arquicexagonal.order_items
  WHERE ...
  GROUP BY product_id;
  ```
- [ ] Definir estrategia de idempotencia (particionar por fecha y hacer `DELETE` + `INSERT` del período, o `MERGE`, para evitar duplicar filas si el job se reintenta).

**Criterio de salida:** el job corre de forma repetible (reintentos no duplican datos) y deja datos consultables en Iceberg.

### Opción B (para necesidad de tiempo real/CDC): Debezium + Kafka + Iceberg Sink

- [ ] Extender el compose con Kafka/Redpanda + Kafka Connect (ver [04](./04-infraestructura-local.md), sección 4.4).
- [ ] Configurar usuario MySQL dedicado de replicación (`REPLICATION SLAVE`, `REPLICATION CLIENT`), distinto del usuario transaccional de la app.
- [ ] Configurar el conector Debezium MySQL source y el Iceberg Kafka Connect Sink (mapeo tabla-a-tabla, `DebeziumTransform` SMT para aplanar el mensaje CDC).
- [ ] Probar un `UPDATE`/`DELETE` en MySQL y confirmar que se refleja como nuevo snapshot en Iceberg.

**Criterio de salida:** cambios en MySQL aparecen en la tabla Iceberg correspondiente dentro de un SLA acordado (ej. < 5 min), sin intervención manual.

> Se puede empezar por la Opción A y migrar a la Opción B más adelante sin cambiar nada del lado .NET/`Infrastructure` (el contrato `IAnalyticsQueryRepository` no sabe cómo llegaron los datos).

---

## Fase 3 — Spike técnico del cliente .NET (Trino) ✅ COMPLETADA (2026-09-08)

**Objetivo:** validar en código real, antes de construir el feature completo, que `trino-csharp-client` funciona como se espera contra el stack de la Fase 1.

- [x] Crear un proyecto de consola descartable que referencie `Trino.Client.ADO` (paquete real en NuGet, ver [06](./06-paquetes-y-dependencias.md)), conecte al Trino local y ejecute un `SELECT` contra la tabla de prueba — funcionó.
- [x] Confirmar mapeo de tipos (`DECIMAL`, `DATE`, `TIMESTAMP`) entre Trino y tipos .NET — `DECIMAL`→`decimal` y `INTEGER`→`int` sin problemas; `DATE` tiene un bug en `GetDateTime()` (ver hallazgo abajo).
- [x] Confirmar mecanismo real de parametrización — **no** es `command.CreateParameter()` (duplica parámetros), es `command.Parameters.Add(new TrinoParameter { Value = ... })`. Confirmado sin riesgo de inyección SQL.
- [ ] Medir latencia de una query simple end-to-end — no medido aún (pendiente si se vuelve relevante para SLA).
- [x] Registrar hallazgos como actualización a [02-estado-ecosistema-dotnet.md](./02-estado-ecosistema-dotnet.md#231-actualización-tras-implementación-real-spike--fase-4-completados) — incluye el bug de `GetDateTime()` con columnas `DATE` (usar `GetValue()` + cast) y la corrección de namespaces reales (`Trino.Data.ADO.Server`, no `Trino.Client`).

**Criterio de salida:** ✅ cumplido — consulta parametrizada real funcionando end-to-end desde C# contra el Trino local.

---

## Fase 4 — Nuevo contexto "Analytics" en la solución (código de producción) ✅ COMPLETADA (2026-09-08)

**Objetivo:** implementar el feature siguiendo la arquitectura de [03-arquitectura-propuesta.md](./03-arquitectura-propuesta.md).

- [x] `Domain`: `IAnalyticsQueryRepository` + entidad de lectura (`ProductSalesSnapshot`) en `Domain/Entities/Analytics/` y `Domain/Interfaces/Repositories/Analytics/`.
- [x] `Application`: DTO (`ProductSalesReportDto`), `Query` + `Validator` + `Handler` en `Application/UseCases/Analytics/Queries/GetProductSalesHistory/`, perfil de AutoMapper en `Application/Mappings/Analytics/`.
- [x] `Infrastructure`: `TrinoOptions` (config simple vía `Configure<T>`, igual que `EmailOptions`), `TrinoConnectionFactory`, `TrinoAnalyticsQueryRepository`, registrados en `InfrastructureExtensions.AddInfrastructure`.
- [x] `API`: `ProductSalesController` (`GET /api/analytics/product-sales/{productId}/history`).
- [x] Ajustado `TransactionBehavior` de MediatR — no solo "no debía aplicar" a Analytics (ya era opt-in vía `ITransactionalRequest`), sino que se corrigió un bug real donde el behavior forzaba una conexión a MySQL igual (ver Fase 3 y [02](./02-estado-ecosistema-dotnet.md)).
- [x] Paquete `Trino.Client.ADO` 1.0.11 agregado a `Infrastructure/ArquicExagonal.Infrastructure.csproj`; sección `Analytics:Trino` agregada a `appsettings.json`.

**Criterio de salida:** ✅ cumplido y verificado con `dotnet run` + `curl` contra la API real:
```
GET /api/analytics/product-sales/1/history?from=2026-09-01&to=2026-09-30
→ 200 OK
[{"productId":1,"snapshotDate":"2026-09-01","totalRevenue":1500,"unitsSold":10},
 {"productId":1,"snapshotDate":"2026-09-02","totalRevenue":2300,"unitsSold":15}]
```
También verificados: `productId` inválido → 400 con mensaje de FluentValidation; `from > to` → 400; rango sin datos → `200 OK` con `[]`.

---

## Fase 5 — Testing

- [ ] **Unit tests** (`Application.Tests`): handler con `IAnalyticsQueryRepository` mockeado (Moq/NSubstitute) — igual que los handlers transaccionales existentes.
- [ ] **Integration tests** (`Integration.Tests`): usar [Testcontainers](https://testcontainers.com/) para levantar MinIO + REST Catalog + Trino de forma efímera en CI (existe soporte de Testcontainers para contenedores genéricos vía `IContainer`, aunque no hay un módulo "Iceberg" dedicado — se orquesta como contenedores Docker genéricos con los mismos parámetros del `docker-compose.iceberg.yml`).
- [ ] Poblar datos de prueba **sintéticos** en el setup del test (nunca fixtures con datos reales de clientes).
- [ ] Test de contrato: verificar que una fecha fuera de rango o `productId` inválido es rechazado por el `Validator` antes de llegar a Trino.

**Criterio de salida:** pipeline de CI verde con tests de integración reproducibles (sin depender de un Trino externo compartido).

---

## Fase 6 — Observabilidad y resiliencia

- [ ] Logging estructurado (Serilog, ya usado en el proyecto) de cada query a Trino: duración, catálogo/schema, filas devueltas — **sin loguear valores de columnas sensibles**.
- [ ] Política de reintentos/circuit breaker con `Polly` (ya es dependencia del proyecto en `Infrastructure`) para tolerar caídas transitorias de Trino, con timeout explícito (una query analítica mal escrita puede escanear mucho dato).
- [ ] Health check (`IHealthCheck`) que valide conectividad a Trino, expuesto en el endpoint de health ya existente/planeado de la API.

**Criterio de salida:** una caída de Trino no tumba la API completa (solo el endpoint de Analytics responde error controlado), y hay métricas/logs suficientes para diagnosticar problemas de performance.

---

## Fase 7 — Camino a producción

- [ ] Reemplazar MinIO por S3 (u otro object storage productivo) y el REST Catalog de referencia por uno gestionado/soportado (AWS Glue Catalog, o Polaris/Nessie autoalojado con HA) según lo decidido en Fase 0.
- [ ] Definir quién opera el clúster Trino en producción (¿self-managed en K8s? ¿servicio gestionado tipo Starburst Galaxy/Athena?) — esto es la mayor decisión operativa de todo el plan.
- [ ] Políticas de retención y ciclo de vida de datos en el lago (expiración de snapshots antiguos de Iceberg vía `expire_snapshots`, compactación de archivos pequeños vía `rewrite_data_files`).
- [ ] Gestión de secretos (credenciales S3, tokens Trino) vía el mecanismo de secretos ya usado por el proyecto (no hardcodear en `appsettings.json` de producción).
- [ ] Definir un runbook operativo básico (a quién avisar, cómo diagnosticar) para incidentes del nuevo componente (caída de Trino, corrupción de catálogo, etc.).

**Criterio de salida:** el feature corre en producción con un owner operativo claro para la infraestructura de datos (esto normalmente excede al equipo que mantiene solo la API .NET).
