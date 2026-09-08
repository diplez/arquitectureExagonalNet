namespace ArquicExagonal.Application.DTOs.Analytics;

public record ProductSalesReportDto(
    int ProductId,
    DateOnly SnapshotDate,
    decimal TotalRevenue,
    int UnitsSold);
