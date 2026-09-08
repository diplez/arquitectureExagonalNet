using ArquicExagonal.Application.DTOs.Analytics;
using MediatR;

namespace ArquicExagonal.Application.UseCases.Analytics.Queries.GetProductSalesHistory;

public record GetProductSalesHistoryQuery(int ProductId, DateOnly From, DateOnly To)
    : IRequest<IReadOnlyList<ProductSalesReportDto>>;
