using ArquicExagonal.Application.DTOs;
using MediatR;

namespace ArquicExagonal.Application.UseCases.Products.Queries.GetAllProducts;

public record GetAllProductsQuery : IRequest<IReadOnlyList<ProductDto>>;
