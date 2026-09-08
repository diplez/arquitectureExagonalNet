namespace ArquicExagonal.Domain.Entities.Analytics;

/// <summary>
/// Proyección de solo lectura del lago analítico (Iceberg). No es una entidad
/// transaccional: no tiene invariantes de dominio ni se persiste desde aquí.
/// </summary>
public record ProductSalesSnapshot(
    int ProductId,
    DateOnly SnapshotDate,
    decimal TotalRevenue,
    int UnitsSold);
