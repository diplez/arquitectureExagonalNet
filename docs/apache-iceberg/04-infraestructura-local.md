# 4. Infraestructura local de desarrollo

Stack mínimo para desarrollar y probar el adaptador sin depender de nube: **MinIO** (S3 compatible) + **REST Catalog** de Iceberg + **Trino** con el conector Iceberg configurado contra ambos. Opcionalmente, **Kafka + Debezium + Iceberg Sink** si se quiere probar el pipeline de CDC completo.

> ⚠️ Las credenciales de ejemplo (`minioadmin`/`minioadmin`, etc.) son **solo para desarrollo local**. Nunca deben usarse en ambientes reales ni quedar hardcodeadas en configuración versionada de producción — ver también [07-riesgos-alternativas-y-datos.md](./07-riesgos-alternativas-y-datos.md).

## 4.1 `docker-compose.iceberg.yml` (mínimo: MinIO + REST Catalog + Trino)

```yaml
name: arquicexagonal-iceberg

services:
  minio:
    image: minio/minio:latest
    container_name: iceberg-minio
    ports:
      - "9000:9000"   # API S3
      - "9001:9001"   # Consola web
    environment:
      MINIO_ROOT_USER: minioadmin
      MINIO_ROOT_PASSWORD: minioadmin
    command: server /data --console-address ":9001"
    volumes:
      - minio-data:/data

  minio-init:
    image: minio/mc:latest
    depends_on:
      - minio
    entrypoint: >
      /bin/sh -c "
      mc alias set local http://minio:9000 minioadmin minioadmin &&
      mc mb --ignore-existing local/warehouse
      "

  iceberg-rest:
    image: apache/iceberg-rest-fixture:latest
    container_name: iceberg-rest-catalog
    depends_on:
      - minio
    ports:
      - "8181:8181"
    environment:
      CATALOG_WAREHOUSE: s3://warehouse/
      CATALOG_IO__IMPL: org.apache.iceberg.aws.s3.S3FileIO
      CATALOG_S3_ENDPOINT: http://minio:9000
      CATALOG_S3_PATH__STYLE__ACCESS: "true"
      AWS_ACCESS_KEY_ID: minioadmin
      AWS_SECRET_ACCESS_KEY: minioadmin
      AWS_REGION: us-east-1

  trino:
    image: trinodb/trino:latest
    container_name: iceberg-trino
    depends_on:
      - iceberg-rest
    ports:
      - "8080:8080"
    volumes:
      - ./infra/trino/iceberg.properties:/etc/trino/catalog/iceberg.properties:ro

volumes:
  minio-data:
```

## 4.2 `infra/trino/iceberg.properties`

```properties
connector.name=iceberg
iceberg.catalog.type=rest
iceberg.rest-catalog.uri=http://iceberg-rest:8181
iceberg.rest-catalog.warehouse=s3://warehouse/
fs.native-s3.enabled=true
s3.endpoint=http://minio:9000
s3.region=us-east-1
s3.path-style-access=true
s3.aws-access-key=minioadmin
s3.aws-secret-key=minioadmin
```

## 4.3 Verificación manual (antes de escribir código .NET)

```bash
docker compose -f docker-compose.iceberg.yml up -d

# Consola Trino embebida en el contenedor
docker exec -it iceberg-trino trino --catalog iceberg

# Dentro de la consola Trino:
CREATE SCHEMA IF NOT EXISTS iceberg.sales;
CREATE TABLE iceberg.sales.product_sales_daily (
    product_id     INTEGER,
    snapshot_date  DATE,
    total_revenue  DECIMAL(18,2),
    units_sold     INTEGER
) WITH (format = 'PARQUET');

INSERT INTO iceberg.sales.product_sales_daily VALUES
    (1, DATE '2026-09-01', 1500.00, 10),
    (1, DATE '2026-09-02', 2300.00, 15);

SELECT * FROM iceberg.sales.product_sales_daily;

-- Time travel (una de las capacidades clave que justifica usar Iceberg vs. vistas MySQL)
SELECT * FROM iceberg.sales.product_sales_daily FOR TIMESTAMP AS OF TIMESTAMP '2026-09-01 00:00:00';
```

Solo después de validar esto manualmente tiene sentido conectar `trino-csharp-client` desde `Infrastructure` (evita debuggear a la vez "¿falla mi código C#?" y "¿falla mi infraestructura?").

## 4.4 Extensión opcional: pipeline CDC completo (Debezium + Kafka + Iceberg Sink)

Solo necesario si se implementa la Fase 2 "ingesta en tiempo real" del plan (ver [05-plan-implementacion-fases.md](./05-plan-implementacion-fases.md)). Servicios adicionales a sumar al compose:

- `zookeeper` + `kafka` (o `redpanda` como alternativa más liviana sin Zookeeper).
- `kafka-connect` con los plugins `debezium-connector-mysql` y `iceberg-kafka-connect` instalados.
- Configurar `log_bin` en MySQL (`binlog_format=ROW`) — **requiere revisar la configuración actual del servidor MySQL del proyecto**, ya que Debezium necesita acceso de replicación (`REPLICATION SLAVE`, `REPLICATION CLIENT`) con un usuario dedicado de solo lectura para CDC (nunca reutilizar el usuario de la app).

Este bloque se detalla como spike separado en la Fase 2 para no sobrecargar el MVP inicial.
