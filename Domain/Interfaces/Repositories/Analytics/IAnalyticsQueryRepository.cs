using ArquicExagonal.Domain.Entities.Analytics;

namespace ArquicExagonal.Domain.Interfaces.Repositories.Analytics;

/// <summary>
/// Puerto de salida de solo lectura hacia el lago analítico (Iceberg vía Trino).
/// Independiente de IProductRepository/IUnitOfWork: no participa de transacciones MySQL.
/// </summary>
public interface IAnalyticsQueryRepository
{
    Task<IReadOnlyList<ProductSalesSnapshot>> GetProductSalesHistoryAsync(
        int productId,
        DateOnly from,
        DateOnly to,
        CancellationToken ct = default);
}
