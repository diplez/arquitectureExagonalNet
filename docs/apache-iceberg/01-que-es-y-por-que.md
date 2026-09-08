# 1. Qué es Apache Iceberg y por qué (o no) aplica aquí

## 1.1 Qué es

Apache Iceberg es un **formato abierto de tabla** (*open table format*) diseñado para conjuntos de datos analíticos muy grandes que viven como archivos (Parquet, ORC o Avro) en almacenamiento de objetos (S3, MinIO, ADLS, GCS, HDFS).

Resuelve problemas que los "data lakes" clásicos (carpetas de Parquet sueltas) no resuelven bien:

- **Transacciones ACID** sobre archivos: un writer no puede dejar el dataset en un estado inconsistente ni corromper lecturas concurrentes.
- **Time travel / rollback**: cada commit genera un *snapshot*; se puede consultar el estado de la tabla "tal como estaba" en un snapshot o timestamp anterior, o revertir.
- **Schema evolution segura**: agregar/renombrar/eliminar columnas sin reescribir todos los archivos, sin los problemas de orden posicional de Hive.
- **Partition evolution**: cambiar el esquema de particionado sin reescribir el histórico.
- **Multi-motor**: la misma tabla puede ser leída/escrita por Spark, Trino, Flink, Dremio, Snowflake, BigQuery, Athena, DuckDB, etc., todos hablando el mismo formato de metadatos vía un **catálogo** compartido (REST Catalog, AWS Glue, Nessie, Polaris, Unity Catalog).

Iceberg **no es una base de datos**: no tiene proceso servidor propio, no expone SQL directamente, no maneja transacciones OLTP de baja latencia (no sirve para reemplazar MySQL). Es metadata + convención de archivos; siempre necesita un motor de cómputo externo para leer o escribir.

## 1.2 Por qué normalmente se usa

Casos de uso típicos donde Iceberg aporta valor real:

- **Data lakehouse analítico**: consolidar datos de múltiples fuentes (varias bases OLTP, eventos, logs) en un solo lugar consultable con SQL por distintos motores, sin duplicar el dato por motor.
- **Grandes volúmenes históricos**: cuando el volumen de datos analíticos crece a cientos de GB/TB y ya no es razonable mantenerlo en la base transaccional (por costo, por impacto en performance del OLTP, por retención larga).
- **Auditoría y reproducibilidad**: *time travel* para auditar "qué veía el reporte el día X" o para debug de pipelines.
- **Separación de cargas OLTP/OLAP**: evitar que consultas analíticas pesadas compitan por recursos con el tráfico transaccional de la aplicación.
- **Interoperabilidad entre equipos/herramientas**: distintos equipos (BI, Data Science, Ingeniería) consultando el mismo dato con herramientas distintas sin ETLs redundantes.

## 1.3 Por qué **no** aplica trivialmente a ArquicExagonal hoy

Revisando el estado actual del proyecto (`ArquicExagonal.Domain`, `Application`, `Infrastructure`, `API` sobre MySQL con EF Core, entidad `Product`), este es un **backend transaccional (OLTP) clásico**, no un sistema analítico. Antes de adoptar Iceberg hay que ser honestos con las señales de alerta:

- No hay (todavía) un volumen de datos que justifique un lago analítico (Iceberg empieza a pagar su complejidad operativa en el rango de decenas/cientos de GB en adelante).
- No hay múltiples motores de consulta ni múltiples equipos consumiendo el mismo dato.
- No hay un requisito explícito de *time travel* o auditoría histórica a nivel de archivo.
- Agregar Iceberg implica sumar **como mínimo**: almacenamiento de objetos (S3/MinIO), un catálogo (REST Catalog/Glue/Nessie), un motor de consulta (Trino/Spark/Dremio) y, si se quiere alimentar desde MySQL, un pipeline de CDC (Debezium + Kafka). Es infraestructura no trivial para un proyecto que hoy es "API + MySQL".

**Conclusión de este documento:** Iceberg es técnicamente viable de integrar (ver arquitectura propuesta), pero el disparador correcto para hacerlo es un **caso de uso analítico/reporting real con volumen creciente**, no una preferencia tecnológica. La sección [07-riesgos-alternativas-y-datos.md](./07-riesgos-alternativas-y-datos.md) detalla alternativas más simples si el objetivo real es "hacer reportes".

Si el objetivo confirmado **sí** es construir una capa analítica/lakehouse (por ejemplo, para BI, data science, o exportar datos a partners), el resto de este plan describe cómo hacerlo sin romper la arquitectura hexagonal existente.
