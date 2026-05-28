using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.Inventory.Movements.Queries;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/movements")]
[Authorize]
public class InventoryMovementsController : ControllerBase
{
    private readonly IMediator _mediator;
    public InventoryMovementsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] MovementType? movementType, [FromQuery] MovementStatus? status,
        [FromQuery] int? warehouseId, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] string? search)
        => Ok(await _mediator.Send(new GetInventoryMovementsQuery
        {
            MovementType = movementType, Status = status, WarehouseId = warehouseId,
            FromDate = fromDate, ToDate = toDate, Search = search
        }));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        return result != null ? Ok(result) : NotFound();
    }

    [HttpGet("pending-transfers")]
    [Authorize(Policy = "StockTransfer.Accept")]
    public async Task<IActionResult> GetPendingTransfers()
        => Ok(await _mediator.Send(new GetPendingTransfersQuery()));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInventoryMovementCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateInventoryMovementCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await _mediator.Send(new DeleteInventoryMovementCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/approve")]
    public async Task<IActionResult> Approve(int id, [FromBody] ApproveInventoryMovementCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/post")]
    public async Task<IActionResult> Post(int id)
    {
        try { await _mediator.Send(new PostMovementJournalEntryCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        try { await _mediator.Send(new CancelInventoryMovementCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/accept")]
    [Authorize(Policy = "StockTransfer.Accept")]
    public async Task<IActionResult> AcceptTransfer(int id, [FromBody] AcceptTransferCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/reject")]
    [Authorize(Policy = "StockTransfer.Reject")]
    public async Task<IActionResult> RejectTransfer(int id, [FromBody] RejectTransferCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
