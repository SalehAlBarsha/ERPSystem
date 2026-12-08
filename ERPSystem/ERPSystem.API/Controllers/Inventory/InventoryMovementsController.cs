using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.Inventory.Movements.Queries;
using ERPSystem.Application.Inventory.Warehouses.Queries;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/movements")]
[Authorize]
public class InventoryMovementsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IAuthorizationService _authorizationService;

    public InventoryMovementsController(IMediator mediator, IAuthorizationService authorizationService)
    {
        _mediator = mediator;
        _authorizationService = authorizationService;
    }

    private async Task<bool> AuthorizePolicyAsync(string policyName)
    {
        var result = await _authorizationService.AuthorizeAsync(User, policyName);
        return result.Succeeded;
    }

    private async Task<bool> HasWarehouseAccessAsync(int warehouseId)
    {
        if (User.IsSystemAdmin()) return true;
        var allowed = await _mediator.Send(new GetWarehousesQuery { UserId = User.GetUserIdString() });
        return allowed.Any(w => w.Id == warehouseId);
    }

    private string GetPolicyName(MovementType type, string action)
    {
        var prefix = type switch
        {
            MovementType.GoodsReceipt => "GoodsReceipt",
            MovementType.GoodsIssue => "GoodsIssue",
            MovementType.StockTransfer => "StockTransfer",
            MovementType.PurchaseReturn => "PurchaseReturn",
            MovementType.SalesReturn => "SalesReturn",
            MovementType.OpeningBalance => "OpeningBalance",
            MovementType.StockAddition or MovementType.ShortageAdjustment or MovementType.OverageAdjustment => "InventoryAdjustment",
            _ => "InventoryAdjustment"
        };

        if (prefix == "OpeningBalance" && action != "View" && action != "Create")
        {
            return "OpeningBalance.Create";
        }

        return $"{prefix}.{action}";
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] MovementType? movementType, [FromQuery] string? movementTypes, [FromQuery] MovementStatus? status,
        [FromQuery] int? warehouseId, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] string? search)
    {
        List<MovementType>? typesList = null;
        if (!string.IsNullOrWhiteSpace(movementTypes))
        {
            typesList = movementTypes.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => Enum.TryParse<MovementType>(s.Trim(), true, out var mt) ? (MovementType?)mt : null)
                .Where(mt => mt.HasValue)
                .Select(mt => mt!.Value)
                .ToList();
        }

        if (typesList != null && typesList.Any())
        {
            foreach (var mt in typesList)
            {
                var policy = GetPolicyName(mt, "View");
                if (!await AuthorizePolicyAsync(policy)) return Forbid();
            }
        }
        else if (movementType.HasValue)
        {
            var policy = GetPolicyName(movementType.Value, "View");
            if (!await AuthorizePolicyAsync(policy)) return Forbid();
        }
        else
        {
            bool authorized = false;
            foreach (MovementType mt in Enum.GetValues(typeof(MovementType)))
            {
                if (await AuthorizePolicyAsync(GetPolicyName(mt, "View")))
                {
                    authorized = true;
                    break;
                }
            }
            if (!authorized) return Forbid();
        }

        if (warehouseId.HasValue && !await HasWarehouseAccessAsync(warehouseId.Value))
            return Forbid();

        return Ok(await _mediator.Send(new GetInventoryMovementsQuery
        {
            MovementType = movementType, MovementTypes = typesList, Status = status, WarehouseId = warehouseId,
            FromDate = fromDate, ToDate = toDate, Search = search
        }));
    }

    [HttpGet("paged")]
    public async Task<IActionResult> GetPaged(
        [FromQuery] MovementType? movementType, 
        [FromQuery] string? movementTypes,
        [FromQuery] MovementStatus? status,
        [FromQuery] int? warehouseId, 
        [FromQuery] DateTime? fromDate, 
        [FromQuery] DateTime? toDate, 
        [FromQuery] string? search,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortLabel = null,
        [FromQuery] string? sortDirection = null)
    {
        List<MovementType>? typesList = null;
        if (!string.IsNullOrWhiteSpace(movementTypes))
        {
            typesList = movementTypes.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => Enum.TryParse<MovementType>(s.Trim(), true, out var mt) ? (MovementType?)mt : null)
                .Where(mt => mt.HasValue)
                .Select(mt => mt!.Value)
                .ToList();
        }

        if (typesList != null && typesList.Any())
        {
            foreach (var mt in typesList)
            {
                var policy = GetPolicyName(mt, "View");
                if (!await AuthorizePolicyAsync(policy)) return Forbid();
            }
        }
        else if (movementType.HasValue)
        {
            var policy = GetPolicyName(movementType.Value, "View");
            if (!await AuthorizePolicyAsync(policy)) return Forbid();
        }
        else
        {
            bool authorized = false;
            foreach (MovementType mt in Enum.GetValues(typeof(MovementType)))
            {
                if (await AuthorizePolicyAsync(GetPolicyName(mt, "View")))
                {
                    authorized = true;
                    break;
                }
            }
            if (!authorized) return Forbid();
        }

        if (warehouseId.HasValue && !await HasWarehouseAccessAsync(warehouseId.Value))
            return Forbid();

        return Ok(await _mediator.Send(new GetInventoryMovementsPagedQuery
        {
            MovementType = movementType,
            MovementTypes = typesList,
            Status = status,
            WarehouseId = warehouseId,
            FromDate = fromDate,
            ToDate = toDate,
            Search = search,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SortLabel = sortLabel,
            SortDirection = sortDirection
        }));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (result == null) return NotFound();

        var policy = GetPolicyName(result.MovementType, "View");
        if (!await AuthorizePolicyAsync(policy)) return Forbid();

        if (!await HasWarehouseAccessAsync(result.WarehouseId) &&
            !(result.DestinationWarehouseId.HasValue && await HasWarehouseAccessAsync(result.DestinationWarehouseId.Value)))
            return Forbid();

        return Ok(result);
    }

    [HttpGet("pending-transfers")]
    [Authorize]
    public async Task<IActionResult> GetPendingTransfers()
    {
        if (!await AuthorizePolicyAsync("StockTransfer.View") && !await AuthorizePolicyAsync("StockTransfer.Accept"))
            return Forbid();

        return Ok(await _mediator.Send(new GetPendingTransfersQuery()));
    }

    [HttpGet("suggested-batches")]
    [Authorize]
    public async Task<IActionResult> GetSuggestedBatches([FromQuery] int itemId, [FromQuery] int warehouseId, [FromQuery] decimal quantity)
    {
        if (!await HasWarehouseAccessAsync(warehouseId))
            return Forbid();

        return Ok(await _mediator.Send(new GetSuggestedBatchesQuery
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            Quantity = quantity
        }));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInventoryMovementCommand command)
    {
        var policy = GetPolicyName(command.MovementType, "Create");
        if (!await AuthorizePolicyAsync(policy)) return Forbid();

        if (!await HasWarehouseAccessAsync(command.WarehouseId))
            return Forbid();

        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("combined-adjustment")]
    public async Task<IActionResult> CreateCombinedAdjustment([FromBody] CreateCombinedAdjustmentCommand command)
    {
        if (!await AuthorizePolicyAsync("InventoryAdjustment.Create")) return Forbid();

        if (command.PostImmediately && !await AuthorizePolicyAsync("InventoryAdjustment.Approve"))
            return Forbid();

        if (!await HasWarehouseAccessAsync(command.WarehouseId))
            return Forbid();

        try
        {
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateInventoryMovementCommand command)
    {
        var movement = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (movement == null) return NotFound();

        var policy = GetPolicyName(movement.MovementType, "Edit");
        if (!await AuthorizePolicyAsync(policy)) return Forbid();
        if (!await HasWarehouseAccessAsync(movement.WarehouseId)) return Forbid();

        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var movement = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (movement == null) return NotFound();

        var policy = GetPolicyName(movement.MovementType, "Delete");
        if (!await AuthorizePolicyAsync(policy)) return Forbid();
        if (!await HasWarehouseAccessAsync(movement.WarehouseId)) return Forbid();

        try { await _mediator.Send(new DeleteInventoryMovementCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/approve")]
    public async Task<IActionResult> Approve(int id, [FromBody] ApproveInventoryMovementCommand command)
    {
        var movement = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (movement == null) return NotFound();

        var action = movement.MovementType == MovementType.StockTransfer ? "Accept" : "Approve";
        var policy = GetPolicyName(movement.MovementType, action);
        if (!await AuthorizePolicyAsync(policy)) return Forbid();
        if (!await HasWarehouseAccessAsync(movement.WarehouseId)) return Forbid();

        try
        {
            command.Id = id;
            if (string.IsNullOrWhiteSpace(command.ApprovedBy))
                command.ApprovedBy = User.Identity?.Name ?? "System";
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/post")]
    public async Task<IActionResult> Post(int id)
    {
        var movement = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (movement == null) return NotFound();

        var action = movement.MovementType == MovementType.StockTransfer ? "Accept" : "Approve";
        var policy = GetPolicyName(movement.MovementType, action);
        if (!await AuthorizePolicyAsync(policy)) return Forbid();
        if (!await HasWarehouseAccessAsync(movement.WarehouseId)) return Forbid();

        try { await _mediator.Send(new PostMovementJournalEntryCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/recall")]
    [Authorize(Policy = "JournalEntries.Unpost")]
    public async Task<IActionResult> Recall(int id)
    {
        try { await _mediator.Send(new RecallInventoryMovementCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var movement = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (movement == null) return NotFound();

        var action = movement.MovementType == MovementType.StockTransfer ? "Accept" : "Approve";
        var policy = GetPolicyName(movement.MovementType, action);
        if (!await AuthorizePolicyAsync(policy)) return Forbid();
        if (!await HasWarehouseAccessAsync(movement.WarehouseId)) return Forbid();

        try { await _mediator.Send(new CancelInventoryMovementCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/accept")]
    [Authorize(Policy = "StockTransfer.Accept")]
    public async Task<IActionResult> AcceptTransfer(int id, [FromBody] AcceptTransferCommand command)
    {
        var movement = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (movement == null) return NotFound();
        if (movement.DestinationWarehouseId.HasValue && !await HasWarehouseAccessAsync(movement.DestinationWarehouseId.Value))
            return Forbid();

        try
        {
            command.Id = id;
            if (string.IsNullOrWhiteSpace(command.ApprovedBy))
                command.ApprovedBy = User.Identity?.Name ?? "System";
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/reject")]
    [Authorize(Policy = "StockTransfer.Reject")]
    public async Task<IActionResult> RejectTransfer(int id, [FromBody] RejectTransferCommand command)
    {
        var movement = await _mediator.Send(new GetInventoryMovementByIdQuery { Id = id });
        if (movement == null) return NotFound();
        if (movement.DestinationWarehouseId.HasValue && !await HasWarehouseAccessAsync(movement.DestinationWarehouseId.Value))
            return Forbid();

        try
        {
            command.Id = id;
            if (string.IsNullOrWhiteSpace(command.RejectedBy))
                command.RejectedBy = User.Identity?.Name ?? "System";
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
