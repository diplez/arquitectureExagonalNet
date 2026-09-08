using ArquicExagonal.Application.DTOs.Analytics;
using ArquicExagonal.Domain.Entities.Analytics;
using AutoMapper;

namespace ArquicExagonal.Application.Mappings.Analytics;

public class ProductSalesMappingProfile : Profile
{
    public ProductSalesMappingProfile()
    {
        CreateMap<ProductSalesSnapshot, ProductSalesReportDto>();
    }
}
