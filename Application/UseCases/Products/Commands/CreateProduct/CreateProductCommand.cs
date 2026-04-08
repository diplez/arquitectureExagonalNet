using ArquicExagonal.Application.Common.Behaviors;
using ArquicExagonal.Application.DTOs;
using MediatR;

namespace ArquicExagonal.Application.UseCases.Products.Commands.CreateProduct;

/// <summary>
/// ITransactionalRequest: este command se ejecuta dentro de una transacción DB automáticamente.
/// </summary>
public record CreateProductCommand(string Name, decimal Price, int Stock)
    : IRequest<ProductDto>, ITransactionalRequest;
