using ArquicExagonal.Application.DTOs;
using ArquicExagonal.Domain.Entities;
using AutoMapper;

namespace ArquicExagonal.Application.Mappings;

public class ProductMappingProfile : Profile
{
    public ProductMappingProfile()
    {
        CreateMap<Product, ProductDto>();
    }
}
