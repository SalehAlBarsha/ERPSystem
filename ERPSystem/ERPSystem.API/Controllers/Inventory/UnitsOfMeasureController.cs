using ERPSystem.Application.Inventory.UnitsOfMeasure.Commands;
using ERPSystem.Application.Inventory.UnitsOfMeasure.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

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

    [HttpGet("{id}")]
    [Authorize(Policy = "UnitsOfMeasure.View")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetUnitOfMeasureByIdQuery { Id = id });
        return result != null ? Ok(result) : NotFound();
    }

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
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "UnitsOfMeasure.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteUnitOfMeasureCommand { Id = id });
            if (!success) return NotFound();
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
