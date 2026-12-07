using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.HR.Payroll.Commands;
using ERPSystem.Application.HR.Payroll.Queries;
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
[Authorize(Policy = "Payroll.View")]
public class PayrollController : ControllerBase
{
    private readonly IMediator _mediator;

    public PayrollController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<Domain.HR.Entities.Payroll>>> GetAll()
    {
        return Ok(await _mediator.Send(new GetPayrollsQuery()));
    }

    [HttpPost("generate")]
    [Authorize(Policy = "Payroll.Create")]
    public async Task<ActionResult<int>> Generate([FromBody] GeneratePayrollCommand command)
    {
        try
        {
            command.Username = User.Identity?.Name ?? "admin";
            var id = await _mediator.Send(command);
            return Ok(id);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("approve")]
    [Authorize(Policy = "Payroll.Post")]
    public async Task<ActionResult<bool>> Approve([FromBody] ApprovePayrollCommand command)
    {
        try
        {
            command.Username = User.Identity?.Name ?? "admin";
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("pay")]
    [Authorize(Policy = "Payroll.Post")]
    public async Task<ActionResult<int>> Pay([FromBody] PayPayrollCommand command)
    {
        try
        {
            command.Username = User.Identity?.Name ?? "admin";
            command.CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString();
            command.IsAdmin = User.IsSystemAdmin();
            var voucherId = await _mediator.Send(command);
            return Ok(voucherId);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
