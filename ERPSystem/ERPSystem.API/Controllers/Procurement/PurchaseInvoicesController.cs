using ERPSystem.Application.Procurement.PurchaseInvoices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/procurement/[controller]")]
[Authorize]
public class PurchaseInvoicesController : ControllerBase
{
    private readonly IMediator _mediator;
    public PurchaseInvoicesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "GoodsReceipts.View")]
    public async Task<IActionResult> GetAll(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int? vendorId = null,
        [FromQuery] ERPSystem.Domain.Procurement.Enums.PurchaseInvoiceStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 15)
    {
        try
        {
            var result = await _mediator.Send(new GetPurchaseInvoicesQuery
            {
                FromDate = fromDate,
                ToDate = toDate,
                VendorId = vendorId,
                Status = status,
                Search = search,
                PageNumber = pageNumber,
                PageSize = pageSize
            });
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "GoodsReceipts.View")]
    public async Task<IActionResult> GetById(int id)
    {
        try { return Ok(await _mediator.Send(new GetPurchaseInvoiceByIdQuery { Id = id })); }
        catch (KeyNotFoundException ex) { return NotFound(new { Error = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost]
    [Authorize(Policy = "GoodsReceipts.Create")]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseInvoiceCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "GoodsReceipts.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdatePurchaseInvoiceCommand command)
    {
        try
        {
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/post")]
    [Authorize(Policy = "JournalEntries.Post")]
    public async Task<IActionResult> Post(int id, [FromBody] PostPurchaseInvoiceCommand? command = null)
    {
        try
        {
            command ??= new PostPurchaseInvoiceCommand();
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/cancel")]
    [Authorize(Policy = "JournalEntries.Unpost")]
    public async Task<IActionResult> Cancel(int id, [FromBody] CancelPurchaseInvoiceCommand? command = null)
    {
        try
        {
            command ??= new CancelPurchaseInvoiceCommand();
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "PurchaseOrders.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeletePurchaseInvoiceCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
