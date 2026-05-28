using ERPSystem.Application.Procurement.PurchaseRequests.Commands;
using ERPSystem.Application.Procurement.PurchaseRequests.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PurchaseRequestsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PurchaseRequestsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "PurchaseRequests.View")]
    public async Task<IActionResult> Get()
    {
        return Ok(await _mediator.Send(new GetPurchaseRequestsQuery()));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "PurchaseRequests.View")]
    public async Task<IActionResult> GetById(int id)
    {
        try { return Ok(await _mediator.Send(new GetPurchaseRequestByIdQuery { Id = id })); }
        catch (Exception ex) { return NotFound(new { Error = ex.Message }); }
    }

    [HttpPost]
    [Authorize(Policy = "PurchaseRequests.Create")]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseRequestCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "PurchaseRequests.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdatePurchaseRequestCommand command)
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
    [Authorize(Policy = "PurchaseRequests.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeletePurchaseRequestCommand { Id = id });
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}/status")]
    [Authorize(Policy = "PurchaseRequests.Edit")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdatePurchaseRequestStatusCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            await _mediator.Send(command);
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
