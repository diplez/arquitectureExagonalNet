# 8. Checklist accionable para arrancar

Usar esta lista como punto de entrada rápido; cada ítem enlaza al documento con el detalle.

## Antes de escribir código

- [ ] Confirmar el caso de uso analítico real y su volumen esperado ([05](./05-plan-implementacion-fases.md), Fase 0).
- [ ] Comparar contra alternativas más simples (réplica de lectura MySQL, tabla resumen, ClickHouse/DuckDB) y descartar si aplican ([07](./07-riesgos-alternativas-y-datos.md), sección 7.2).
- [ ] Decidir: catálogo, almacenamiento y motor de consulta ([05](./05-plan-implementacion-fases.md), Fase 0).
- [ ] Identificar si las tablas fuente tienen columnas sensibles y definir qué se lleva al lago ([07](./07-riesgos-alternativas-y-datos.md), sección 7.3).

## Spike técnico

- [ ] Levantar `docker-compose.iceberg.yml` local (MinIO + REST Catalog + Trino) — [04](./04-infraestructura-local.md).
- [ ] Verificar `CREATE TABLE`, `INSERT`, `SELECT` y `FOR TIMESTAMP AS OF` desde la consola `trino` — [04](./04-infraestructura-local.md), sección 4.3.
- [ ] Probar `trino-csharp-client` desde un proyecto de consola descartable contra ese Trino local — [05](./05-plan-implementacion-fases.md), Fase 3.

## Implementación (si el spike valida el enfoque)

- [ ] Elegir mecanismo de ingesta: batch vía Trino federated query (más simple) o CDC con Debezium+Kafka (tiempo real) — [05](./05-plan-implementacion-fases.md), Fase 2.
- [ ] Implementar el contexto `Analytics` en `Domain`/`Application`/`Infrastructure`/`API` siguiendo [03-arquitectura-propuesta.md](./03-arquitectura-propuesta.md).
- [ ] Agregar tests unitarios y de integración (Testcontainers) — [05](./05-plan-implementacion-fases.md), Fase 5.
- [ ] Agregar logging, health check y política de reintentos con Polly — [05](./05-plan-implementacion-fases.md), Fase 6.

## Antes de producción

- [ ] Definir owner operativo de la infraestructura de datos (Trino/Kafka/catálogo) — [05](./05-plan-implementacion-fases.md), Fase 7.
- [ ] Migrar de MinIO/REST Catalog de referencia a la infraestructura productiva elegida.
- [ ] Automatizar mantenimiento de tablas Iceberg (`expire_snapshots`, `rewrite_data_files`).
- [ ] Gestión de secretos fuera de archivos de configuración versionados.
