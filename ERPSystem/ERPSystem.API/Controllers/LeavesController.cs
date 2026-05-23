using ERPSystem.Application.HR.Leaves.Commands;
using ERPSystem.Application.HR.Leaves.Queries;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LeavesController : ControllerBase
{
    private readonly IMediator _mediator;

    public LeavesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [Authorize(Policy = "Leaves.View")]
    public async Task<ActionResult<List<LeaveRequest>>> GetAll([FromQuery] int? employeeId)
    {
        return Ok(await _mediator.Send(new GetLeaveRequestsQuery { EmployeeId = employeeId }));
    }

    [HttpPost]
    [Authorize(Policy = "Leaves.Create")]
    public async Task<ActionResult<int>> Create([FromBody] CreateLeaveRequestCommand command)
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

    [HttpPut("{id}/status")]
    [Authorize(Policy = "Leaves.Approve")]
    public async Task<ActionResult> UpdateStatus(int id, [FromBody] UpdateStatusRequest request)
    {
        try
        {
            var username = User.Identity?.Name ?? "admin";
            var success = await _mediator.Send(new UpdateLeaveRequestStatusCommand 
            { 
                Id = id, 
                Status = request.Status,
                Username = username
            });

            if (!success) return NotFound();
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}

public class UpdateStatusRequest
{
    public LeaveStatus Status { get; set; }
}
