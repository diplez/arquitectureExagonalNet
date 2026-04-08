using ArquicExagonal.Application.DTOs;
using ArquicExagonal.Domain.Entities;
using ArquicExagonal.Domain.Exceptions;
using ArquicExagonal.Domain.Interfaces.Repositories;
using AutoMapper;
using MediatR;

namespace ArquicExagonal.Application.UseCases.Products.Queries.GetProductById;

public class GetProductByIdQueryHandler : IRequestHandler<GetProductByIdQuery, ProductDto>
{
    private readonly IProductRepository _productRepository;
    private readonly IMapper _mapper;

    public GetProductByIdQueryHandler(IProductRepository productRepository, IMapper mapper)
    {
        _productRepository = productRepository;
        _mapper = mapper;
    }

    public async Task<ProductDto> Handle(GetProductByIdQuery request, CancellationToken ct)
    {
        var product = await _productRepository.GetByIdAsync(request.Id, ct)
            ?? throw new NotFoundException(nameof(Product), request.Id);

        return _mapper.Map<ProductDto>(product);
    }
}
