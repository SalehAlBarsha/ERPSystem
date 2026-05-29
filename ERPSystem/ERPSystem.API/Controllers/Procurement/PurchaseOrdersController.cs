using ERPSystem.Application.Procurement.PurchaseOrders.Commands;
using ERPSystem.Application.Procurement.PurchaseOrders.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PurchaseOrdersController : ControllerBase
{
    private readonly IMediator _mediator;
    public PurchaseOrdersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "PurchaseOrders.View")]
    public async Task<IActionResult> Get()
    {
        return Ok(await _mediator.Send(new GetPurchaseOrdersQuery()));
    }

    [HttpGet("paged")]
    [Authorize(Policy = "PurchaseOrders.View")]
    public async Task<IActionResult> GetPaged(
        [FromQuery] string? search,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortLabel = null,
        [FromQuery] string? sortDirection = null)
    {
        var query = new GetPurchaseOrdersPagedQuery
        {
            Search = search,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SortLabel = sortLabel,
            SortDirection = sortDirection
        };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "PurchaseOrders.View")]
    public async Task<IActionResult> GetById(int id)
    {
        try { return Ok(await _mediator.Send(new GetPurchaseOrderByIdQuery { Id = id })); }
        catch (Exception ex) { return NotFound(new { Error = ex.Message }); }
    }

    [HttpPost]
    [Authorize(Policy = "PurchaseOrders.Create")]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseOrderCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "PurchaseOrders.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdatePurchaseOrderCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            await _mediator.Send(command);
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "PurchaseOrders.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeletePurchaseOrderCommand { Id = id });
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}/status")]
    [Authorize(Policy = "PurchaseOrders.Edit")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdatePurchaseOrderStatusCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            await _mediator.Send(command);
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("{id}/export")]
    [Authorize(Policy = "PurchaseOrders.View")]
    public async Task<IActionResult> ExportExcel(int id)
    {
        try
        {
            var fileBytes = await _mediator.Send(new ExportPurchaseOrderExcelQuery { Id = id });
            return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"PurchaseOrder_{id}.xlsx");
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
