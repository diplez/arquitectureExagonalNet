# 2. Estado real del ecosistema Iceberg en .NET (investigación, septiembre 2026)

Esta sección resume la investigación hecha sobre soporte de Apache Iceberg en el ecosistema .NET/C#, para decidir con qué construir el adaptador de infraestructura.

## 2.1 Hallazgo principal

**No existe un SDK/cliente nativo en .NET para leer o escribir archivos y metadatos Iceberg directamente.** A diferencia de:

- **Java**: `org.apache.iceberg` (implementación de referencia, completa).
- **Python**: `pyiceberg` (lectura/escritura nativa, sin JVM).
- **Rust**: `iceberg-rust` (en desarrollo activo, ya usable para lectura y catálogos).
- **Go**: `iceberg-go`.

...no hay un proyecto equivalente y maduro en C#/.NET a fecha de esta investigación. Esto significa que **no se puede** simplemente instalar un paquete NuGet `Apache.Iceberg` y manipular tablas localmente desde `Infrastructure`.

## 2.2 Opciones reales para conectar .NET con Iceberg

| Opción | Cómo funciona | Madurez | Recomendado |
|---|---|---|---|
| **Trino + `trino-csharp-client`** | .NET habla SQL vía red a un clúster Trino, que tiene el [conector Iceberg](https://trino.io/docs/current/connector/iceberg.html) nativo (lectura y escritura). El cliente oficial [`trinodb/trino-csharp-client`](https://github.com/trinodb/trino-csharp-client) expone `Trino.Client` (SDK) y `Trino.Data.ADO` (wrapper `DbConnection`/`DbCommand`/`IDataReader` estándar ADO.NET). | En desarrollo activo (presentado en Trino Summit 2024/2026), aún sin release 1.0 estable, pero funcional y mantenido por el proyecto Trino. | ✅ **Sí — opción principal de este plan** |
| **Dremio / Starburst / Athena vía JDBC-ODBC (Simba drivers)** | Motores comerciales con conectores Iceberg completos; se accede desde .NET vía ODBC (`System.Data.Odbc`) usando el driver ODBC de Simba. | Maduro (drivers comerciales), pero requiere licenciamiento o servicio gestionado. | Alternativa si ya hay contrato con Dremio/Starburst/AWS. |
| **REST Catalog directo (`HttpClient`)** | El [Iceberg REST Catalog Spec](https://iceberg.apache.org/rest-catalog-spec/) es un OpenAPI estándar; se puede generar un cliente tipado (NSwag/Kiota) para **leer metadatos** de tablas (esquema, snapshots, ubicación de archivos). | Solo cubre metadata/catálogo, **no** hace `SELECT`/`INSERT` de datos: para leer filas reales de Parquet aún se necesita un motor de lectura Parquet + lógica de manifest/snapshot de Iceberg, que no está implementada en .NET. | ❌ No viable como única solución; solo útil para introspección/gobierno. |
| **DuckDB + extensión `duckdb-iceberg`** | DuckDB soporta lectura de tablas Iceberg standalone (sin catálogo) y, desde v1.4, escritura contra un REST Catalog. Existe el binding `DuckDB.NET`, pero **no hay confirmación de que exponga la extensión Iceberg** de forma directa desde C#; normalmente se ejecuta vía `INSTALL/LOAD iceberg;` en SQL embebido. | La extensión de DuckDB es reciente y evoluciona rápido (soporte de escritura solo desde 2025-2026). El binding .NET es de terceros. | ⚠️ Viable para procesos batch embebidos (ETL/analítica ligera dentro de un job .NET), no recomendado como capa de servicio de una API. |
| **Sidecar en Python/Java** | Levantar un microservicio en Python (`pyiceberg` + FastAPI) o Java (Spark/Flink job) que sí tiene soporte nativo completo, y que la API .NET consuma vía HTTP/gRPC. | Máxima madurez y flexibilidad (acceso a todo el ecosistema Iceberg real). | Alternativa válida si se necesita escritura fina de Iceberg sin pasar por un motor SQL. Añade un lenguaje/runtime extra al stack. |

## 2.3 Decisión propuesta

**Usar Trino como motor de consulta y `trino-csharp-client` (`Trino.Client` + `Trino.Data.ADO`) como cliente .NET.**

Razones:

1. Es la ruta con **mejor relación madurez/simplicidad**: Trino es el motor de referencia para Iceberg en la industria (Netflix, Apple, LinkedIn lo usan así), con soporte SQL completo (lectura y escritura, `MERGE`, particionado, *time travel* vía `FOR VERSION AS OF` / `FOR TIMESTAMP AS OF`).
2. El cliente C# expone una interfaz **ADO.NET estándar** (`DbConnection`, `DbCommand`, `IDataReader`), lo que permite integrarlo en `Infrastructure` de la misma forma en que ya se integra EF Core con MySQL — sin acoplar el `Domain`/`Application` a Trino.
3. Trino puede consultar **tanto Iceberg como MySQL** (tiene conector MySQL también), lo que en el futuro permitiría *federated queries* si hiciera falta cruzar datos operacionales con el lago sin duplicar todo.
4. No requiere licencias comerciales (Trino es Apache 2.0); MinIO Community Edition y el REST Catalog de referencia también son OSS.

**Riesgo aceptado:** `trino-csharp-client` no tiene aún versión 1.0 estable. Mitigación: aislarlo completamente detrás de la interfaz `IAnalyticsQueryRepository` (puerto de dominio) para poder reemplazarlo por otro cliente (ODBC/JDBC-bridge) sin tocar `Application`/`Domain` si el proyecto cambia de rumbo.

### 2.3.1 Actualización tras implementación real (spike + Fase 4 completados)

Al implementar el adaptador real se verificaron varias diferencias entre el README público del repo y lo que efectivamente está publicado/funciona en NuGet:

- **Paquetes reales en NuGet.org**: no existen paquetes llamados exactamente `Trino.Client`/`Trino.Data.ADO`. Los que sí están publicados y funcionan son **`Trino.Client.CSharp`** (dependencia transitiva) y **`Trino.Client.ADO`** — instalado y probado en este proyecto en la versión **1.0.11**. Los ensamblados resultantes sí se llaman `Trino.Client.dll` y `Trino.Data.ADO.dll` (coincide con lo documentado), pero el **namespace real de `TrinoConnection`/`TrinoConnectionProperties`/`TrinoCommand` es `Trino.Data.ADO.Server`**, no `Trino.Client` como sugiere el README.
- **Parametrización real**: `TrinoCommand` no expone un `CreateParameter()` utilizable como en ADO.NET clásico — usarlo duplica el parámetro al agregarlo después a `Parameters` (error observado: *"Incorrect number of parameters: expected N but found 2N"*). La forma correcta es instanciar `new Trino.Data.ADO.TrinoParameter { Value = ... }` y agregarlo directo a `command.Parameters.Add(...)`. Confirmado funcionando con `WHERE col = ? AND col2 >= ?`.
- **Bug de tipos con columnas `DATE`**: `TrinoDataReader.GetDateTime(i)` lanza `ArgumentException: Column is type date but a value of type timestamp was expected` contra columnas Iceberg `DATE` (solo acepta `TIMESTAMP`). Workaround verificado: leer con `(DateTime)reader.GetValue(i)`, que sí devuelve un `DateTime` correcto también para columnas `DATE`.
- Con estos tres ajustes, el flujo completo **API → MediatR → Application → `IAnalyticsQueryRepository` → Trino → Iceberg REST Catalog → MinIO** fue probado end-to-end y responde `200 OK` con datos reales (ver código final en `Infrastructure/Analytics/`).
- **Hallazgo no relacionado con Iceberg pero que lo bloqueaba**: el `TransactionBehavior<TRequest,TResponse>` del proyecto recibía `IUnitOfWork` **por constructor**, lo que hacía que MediatR intentara resolver `AppDbContext` (y por lo tanto conectar a MySQL vía `ServerVersion.AutoDetect`) para **cualquier** request, incluidas las queries de Analytics que no implementan `ITransactionalRequest`. Se corrigió resolviendo `IUnitOfWork` de forma perezosa desde `IServiceProvider` dentro de `Handle()`, solo cuando el request sí es transaccional (ver `Application/Common/Behaviors/TransactionBehavior.cs`). Sin este fix, el endpoint de Analytics fallaba con 500 si MySQL no estaba disponible, aunque no lo necesite.

## 2.4 Ingesta de datos (MySQL → Iceberg)

Para poblar el lago desde la base transaccional actual sin acoplar el proceso .NET a esa responsabilidad, la vía estándar de la industria es:

```
MySQL (binlog) → Debezium (Kafka Connect source) → Kafka topics → Iceberg Sink Connector (Kafka Connect) → Tablas Iceberg
```

- **Debezium MySQL connector**: lee el binlog de MySQL y publica cada INSERT/UPDATE/DELETE como evento CDC en un tópico Kafka.
- **Apache Iceberg Kafka Connect Sink** (`iceberg-kafka-connect`, proyecto oficial de Apache Iceberg): consume esos eventos y los escribe como filas en tablas Iceberg, soportando upsert vía CDC (usando `_cdc.op` para aplicar insert/update/delete).
- Nota operativa: Confluent marcó el conector legacy "MySQL CDC Source (Debezium) \[Legacy\]" con fin de vida el 31 de marzo de 2026; usar la versión **V2** o la imagen oficial `debezium/connect` (no ligada a Confluent Cloud) si se auto-gestiona Kafka Connect.

Esto corre **fuera** del proceso .NET (en Kafka Connect), por lo que no requiere ningún cliente Iceberg en C#: solo se necesita que la app .NET no cambie su forma de escribir en MySQL (Debezium es no intrusivo, lee el binlog).

Alternativa más simple sin Kafka (para volúmenes menores o sin necesidad de tiempo real): **jobs batch programados** (ej. un Trino `INSERT INTO iceberg_table SELECT ... FROM mysql.table` corriendo nightly, usando el conector MySQL de Trino como *federated query*). Ver fases en [05-plan-implementacion-fases.md](./05-plan-implementacion-fases.md).
