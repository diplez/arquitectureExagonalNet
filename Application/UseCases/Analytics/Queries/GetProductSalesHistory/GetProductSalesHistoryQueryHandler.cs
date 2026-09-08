using ArquicExagonal.Application.DTOs.Analytics;
using ArquicExagonal.Domain.Interfaces.Repositories.Analytics;
using AutoMapper;
using MediatR;

namespace ArquicExagonal.Application.UseCases.Analytics.Queries.GetProductSalesHistory;

public class GetProductSalesHistoryQueryHandler
    : IRequestHandler<GetProductSalesHistoryQuery, IReadOnlyList<ProductSalesReportDto>>
{
    private readonly IAnalyticsQueryRepository _analyticsRepository;
    private readonly IMapper _mapper;

    public GetProductSalesHistoryQueryHandler(IAnalyticsQueryRepository analyticsRepository, IMapper mapper)
    {
        _analyticsRepository = analyticsRepository;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<ProductSalesReportDto>> Handle(
        GetProductSalesHistoryQuery request, CancellationToken ct)
    {
        var snapshots = await _analyticsRepository.GetProductSalesHistoryAsync(
            request.ProductId, request.From, request.To, ct);

        return _mapper.Map<IReadOnlyList<ProductSalesReportDto>>(snapshots);
    }
}
