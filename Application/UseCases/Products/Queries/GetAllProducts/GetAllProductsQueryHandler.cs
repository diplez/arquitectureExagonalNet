using ArquicExagonal.Application.DTOs;
using ArquicExagonal.Domain.Interfaces.Repositories;
using AutoMapper;
using MediatR;

namespace ArquicExagonal.Application.UseCases.Products.Queries.GetAllProducts;

public class GetAllProductsQueryHandler : IRequestHandler<GetAllProductsQuery, IReadOnlyList<ProductDto>>
{
    private readonly IProductRepository _productRepository;
    private readonly IMapper _mapper;

    public GetAllProductsQueryHandler(IProductRepository productRepository, IMapper mapper)
    {
        _productRepository = productRepository;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<ProductDto>> Handle(GetAllProductsQuery request, CancellationToken ct)
    {
        var products = await _productRepository.GetAllAsync(ct);
        return _mapper.Map<IReadOnlyList<ProductDto>>(products);
    }
}
