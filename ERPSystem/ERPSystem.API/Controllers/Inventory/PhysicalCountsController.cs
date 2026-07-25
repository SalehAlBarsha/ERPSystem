using ERPSystem.Application.Inventory.PhysicalCounts.Commands;
using ERPSystem.Application.Inventory.PhysicalCounts.Queries;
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

    [HttpGet]
    [Authorize(Policy = "InventoryReports.View")]
    public async Task<IActionResult> Get(
        [FromQuery] int? warehouseId,
        [FromQuery] PhysicalCountStatus? status,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 10)
    {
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

    [HttpGet("{id}")]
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
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "InventoryAdjustment.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdatePhysicalCountCommand command)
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

    [HttpPost("{id}/approve")]
    [Authorize(Policy = "InventoryAdjustment.Approve")]
    public async Task<IActionResult> Approve(int id)
    {
        try
        {
            var success = await _mediator.Send(new ApprovePhysicalCountCommand { Id = id });
            return Ok(new { Success = success });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
