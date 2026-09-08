using ArquicExagonal.Domain.Entities.Analytics;
using ArquicExagonal.Domain.Interfaces.Repositories.Analytics;
using ArquicExagonal.Infrastructure.Analytics.Trino;
using Trino.Data.ADO;
using Trino.Data.ADO.Server;

namespace ArquicExagonal.Infrastructure.Analytics.Repositories;

/// <summary>
/// Adaptador de salida: implementa IAnalyticsQueryRepository consultando Iceberg vía Trino.
/// Único punto del proyecto que conoce Trino/Iceberg; reemplazable sin tocar Domain/Application.
/// </summary>
public class TrinoAnalyticsQueryRepository : IAnalyticsQueryRepository
{
    private readonly TrinoConnectionFactory _connectionFactory;

    public TrinoAnalyticsQueryRepository(TrinoConnectionFactory connectionFactory)
        => _connectionFactory = connectionFactory;

    public async Task<IReadOnlyList<ProductSalesSnapshot>> GetProductSalesHistoryAsync(
        int productId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        using var connection = _connectionFactory.Create();
        connection.Open();

        using var command = new TrinoCommand(connection, """
            SELECT product_id, snapshot_date, total_revenue, units_sold
            FROM product_sales_daily
            WHERE product_id = ? AND snapshot_date BETWEEN ? AND ?
            ORDER BY snapshot_date
            """);

        // Parametrización real verificada: TrinoCommand.CreateParameter() duplica el parámetro
        // al agregarlo a Parameters; se debe instanciar TrinoParameter directamente.
        command.Parameters.Add(new TrinoParameter { Value = productId });
        command.Parameters.Add(new TrinoParameter { Value = from.ToDateTime(TimeOnly.MinValue) });
        command.Parameters.Add(new TrinoParameter { Value = to.ToDateTime(TimeOnly.MinValue) });

        var result = new List<ProductSalesSnapshot>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            // GetDateTime(i) de este cliente exige columnas TIMESTAMP y lanza con DATE
            // (verificado en el spike); se lee vía GetValue para columnas DATE.
            var snapshotDate = (DateTime)reader.GetValue(1);

            result.Add(new ProductSalesSnapshot(
                reader.GetInt32(0),
                DateOnly.FromDateTime(snapshotDate),
                reader.GetDecimal(2),
                reader.GetInt32(3)));
        }
        return result;
    }
}
