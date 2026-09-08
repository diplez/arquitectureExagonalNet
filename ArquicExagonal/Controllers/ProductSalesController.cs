using ArquicExagonal.Application.DTOs.Analytics;
using ArquicExagonal.Application.UseCases.Analytics.Queries.GetProductSalesHistory;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ArquicExagonal.API.Controllers;

[ApiController]
[Route("api/analytics/product-sales")]
[Produces("application/json")]
public class ProductSalesController : ControllerBase
{
    private readonly IMediator _mediator;

    public ProductSalesController(IMediator mediator) => _mediator = mediator;

    /// <summary>Histórico de ventas de un producto, leído desde el lago Iceberg (vía Trino).</summary>
    [HttpGet("{productId:int}/history")]
    [ProducesResponseType(typeof(IReadOnlyList<ProductSalesReportDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductSalesReportDto>>> GetHistory(
        int productId, [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct)
    {
        var query = new GetProductSalesHistoryQuery(productId, from, to);
        return Ok(await _mediator.Send(query, ct));
    }
}
