using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.Inventory.PhysicalCounts.Commands;
using ERPSystem.Application.Inventory.PhysicalCounts.Queries;
using ERPSystem.Application.Inventory.Warehouses.Queries;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/physical-counts")]
[Authorize]
public class PhysicalCountsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PhysicalCountsController(IMediator mediator) => _mediator = mediator;

    private async Task<bool> HasWarehouseAccessAsync(int warehouseId)
    {
        if (User.IsSystemAdmin()) return true;
        var allowed = await _mediator.Send(new GetWarehousesQuery { UserId = User.GetUserIdString() });
        return allowed.Any(w => w.Id == warehouseId);
    }

    [HttpGet]
    [Authorize(Policy = "InventoryAdjustment.View")]
    public async Task<IActionResult> Get(
        [FromQuery] int? warehouseId,
        [FromQuery] PhysicalCountStatus? status,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 10)
    {
        if (warehouseId.HasValue && !await HasWarehouseAccessAsync(warehouseId.Value))
            return Forbid();

        return Ok(await _mediator.Send(new GetPhysicalCountsQuery
        {
            WarehouseId = warehouseId,
            Status = status,
            FromDate = fromDate,
            ToDate = toDate,
            PageNumber = pageNumber,
            PageSize = pageSize
        }));
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "InventoryReports.View")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetPhysicalCountByIdQuery { Id = id });
        return result != null ? Ok(result) : NotFound();
    }

    [HttpPost]
    [Authorize(Policy = "InventoryAdjustment.Create")]
    public async Task<IActionResult> Create([FromBody] CreatePhysicalCountCommand command)
    {
        try
        {
            if (!await HasWarehouseAccessAsync(command.WarehouseId))
                return Forbid();
            if (string.IsNullOrWhiteSpace(command.CreatedBy))
                command.CreatedBy = User.Identity?.Name ?? "System";
            return Ok(new { Id = await _mediator.Send(command) });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "InventoryAdjustment.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdatePhysicalCountCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            if (string.IsNullOrWhiteSpace(command.UpdatedBy))
                command.UpdatedBy = User.Identity?.Name ?? "System";
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id:int}/approve")]
    [Authorize(Policy = "InventoryAdjustment.Approve")]
    public async Task<IActionResult> Approve(int id)
    {
        try
        {
            var success = await _mediator.Send(new ApprovePhysicalCountCommand { Id = id, ApprovedBy = User.Identity?.Name ?? "System" });
            return Ok(new { Success = success });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("{id:int}/export-excel")]
    [Authorize(Policy = "InventoryReports.View")]
    public async Task<IActionResult> ExportExcel(int id)
    {
        try
        {
            var bytes = await _mediator.Send(new ExportPhysicalCountExcelQuery { Id = id });
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"PhysicalCount_{id}.xlsx");
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id:int}/import-excel")]
    [Authorize(Policy = "InventoryAdjustment.Edit")]
    public async Task<IActionResult> ImportExcel(int id, Microsoft.AspNetCore.Http.IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الملف فارغ أو غير صالح.");

        try
        {
            using var ms = new System.IO.MemoryStream();
            await file.CopyToAsync(ms);
            var result = await _mediator.Send(new ImportPhysicalCountExcelCommand
            {
                Id = id,
                FileContent = ms.ToArray()
            });

            if (result.Success)
            {
                return Ok(result);
            }
            return BadRequest(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "InventoryAdjustment.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeletePhysicalCountCommand { Id = id });
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id:int}/cancel")]
    [Authorize(Policy = "InventoryAdjustment.Edit")]
    public async Task<IActionResult> Cancel(int id, [FromQuery] string? reason)
    {
        try
        {
            var success = await _mediator.Send(new CancelPhysicalCountCommand { Id = id, Reason = reason });
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
