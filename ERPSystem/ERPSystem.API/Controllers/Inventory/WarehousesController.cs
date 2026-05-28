using ERPSystem.Application.Inventory.Warehouses.Commands;
using ERPSystem.Application.Inventory.Warehouses.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/warehouses")]
[Authorize]
public class WarehousesController : ControllerBase
{
    private readonly IMediator _mediator;
    public WarehousesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Warehouses.View")]
    public async Task<IActionResult> Get()
        => Ok(await _mediator.Send(new GetWarehousesQuery()));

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
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Warehouses.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await _mediator.Send(new DeleteWarehouseCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
