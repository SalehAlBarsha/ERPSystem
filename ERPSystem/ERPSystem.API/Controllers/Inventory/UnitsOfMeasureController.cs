using ERPSystem.Application.Inventory.UnitsOfMeasure.Commands;
using ERPSystem.Application.Inventory.UnitsOfMeasure.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/units-of-measure")]
[Authorize]
public class UnitsOfMeasureController : ControllerBase
{
    private readonly IMediator _mediator;
    public UnitsOfMeasureController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "UnitsOfMeasure.View")]
    public async Task<IActionResult> Get()
        => Ok(await _mediator.Send(new GetUnitsOfMeasureQuery()));

    [HttpPost]
    [Authorize(Policy = "UnitsOfMeasure.Create")]
    public async Task<IActionResult> Create([FromBody] CreateUnitOfMeasureCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "UnitsOfMeasure.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUnitOfMeasureCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "UnitsOfMeasure.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await _mediator.Send(new DeleteUnitOfMeasureCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
