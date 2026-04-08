using ArquicExagonal.Application.DTOs;
using MediatR;

namespace ArquicExagonal.Application.UseCases.Products.Queries.GetProductById;

public record GetProductByIdQuery(int Id) : IRequest<ProductDto>;
