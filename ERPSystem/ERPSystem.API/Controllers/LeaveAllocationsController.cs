using ERPSystem.Application.HR.LeaveAllocations.Commands;
using ERPSystem.Application.HR.LeaveAllocations.Queries;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Leaves.View")]
public class LeaveAllocationsController : ControllerBase
{
    private readonly IMediator _mediator;

    public LeaveAllocationsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<LeaveAllocation>>> Get([FromQuery] int? employeeId, [FromQuery] int? year)
    {
        return Ok(await _mediator.Send(new GetLeaveAllocationsQuery { EmployeeId = employeeId, Year = year }));
    }

    [HttpPost]
    [Authorize(Policy = "Leaves.Approve")]
    public async Task<ActionResult<int>> Create([FromBody] CreateLeaveAllocationCommand command)
    {
        try
        {
            var id = await _mediator.Send(command);
            return Ok(id);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Leaves.Approve")]
    public async Task<ActionResult> Update(int id, [FromBody] UpdateLeaveAllocationCommand command)
    {
        try
        {
            if (id != command.Id) return BadRequest(new { message = "معرف السجل غير متطابق." });
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Leaves.Approve")]
    public async Task<ActionResult> Delete(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteLeaveAllocationCommand { Id = id });
            if (!success) return NotFound();
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
