using ERPSystem.Application.Inventory.Warehouses.Commands;
using ERPSystem.Application.Inventory.Warehouses.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WarehousesController : ControllerBase
{
    private readonly IMediator _mediator;
    public WarehousesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Warehouses.View")]
    public async Task<IActionResult> Get()
    {
        var query = new GetWarehousesQuery();
        return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Authorize(Policy = "Warehouses.Create")]
    public async Task<IActionResult> Create([FromBody] CreateWarehouseCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Warehouses.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateWarehouseCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Warehouses.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var cmd = new DeleteWarehouseCommand { Id = id };
            var success = await _mediator.Send(cmd);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
