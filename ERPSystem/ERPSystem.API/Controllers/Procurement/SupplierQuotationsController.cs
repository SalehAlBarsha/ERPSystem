using ERPSystem.Application.Procurement.SupplierQuotations.Commands;
using ERPSystem.Application.Procurement.SupplierQuotations.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SupplierQuotationsController : ControllerBase
{
    private readonly IMediator _mediator;
    public SupplierQuotationsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "SupplierQuotations.View")]
    public async Task<IActionResult> Get()
    {
        return Ok(await _mediator.Send(new GetSupplierQuotationsQuery()));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "SupplierQuotations.View")]
    public async Task<IActionResult> GetById(int id)
    {
        try { return Ok(await _mediator.Send(new GetSupplierQuotationByIdQuery { Id = id })); }
        catch (Exception ex) { return NotFound(new { Error = ex.Message }); }
    }

    [HttpGet("compare/{purchaseRequestId}")]
    [Authorize(Policy = "SupplierQuotations.Compare")]
    public async Task<IActionResult> Compare(int purchaseRequestId)
    {
        try { return Ok(await _mediator.Send(new CompareQuotationsQuery { PurchaseRequestId = purchaseRequestId })); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost]
    [Authorize(Policy = "SupplierQuotations.Create")]
    public async Task<IActionResult> Create([FromBody] CreateSupplierQuotationCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "SupplierQuotations.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSupplierQuotationCommand command)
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
    [Authorize(Policy = "SupplierQuotations.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeleteSupplierQuotationCommand { Id = id });
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
