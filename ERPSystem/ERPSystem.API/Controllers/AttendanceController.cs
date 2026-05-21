using ERPSystem.Application.HR.Attendance.Commands;
using ERPSystem.Application.HR.Attendance.Queries;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AttendanceController : ControllerBase
{
    private readonly IMediator _mediator;

    public AttendanceController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<AttendanceRecord>>> GetAll([FromQuery] int? employeeId, [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate)
    {
        return Ok(await _mediator.Send(new GetAttendanceRecordsQuery 
        { 
            EmployeeId = employeeId, 
            StartDate = startDate, 
            EndDate = endDate 
        }));
    }

    [HttpGet("report")]
    public async Task<ActionResult<AttendanceReportDto>> GetReport([FromQuery] int year, [FromQuery] int month, [FromQuery] int? employeeId)
    {
        return Ok(await _mediator.Send(new GetAttendanceReportQuery 
        { 
            Year = year, 
            Month = month, 
            EmployeeId = employeeId 
        }));
    }

    [HttpPost("save-daily")]
    public async Task<ActionResult<bool>> SaveDaily([FromBody] SaveDailyAttendanceCommand command)
    {
        try
        {
            command.Username = User.Identity?.Name ?? "admin";
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("check-in")]
    public async Task<ActionResult<bool>> CheckIn([FromBody] MobileCheckInRequest request)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null)
            return Unauthorized();

        try
        {
            var result = await _mediator.Send(new MobileCheckInCommand
            {
                UserId = int.Parse(userIdClaim.Value),
                Latitude = request.Latitude,
                Longitude = request.Longitude,
                DeviceIdentifier = request.DeviceIdentifier,
                Notes = request.Notes
            });
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("check-out")]
    public async Task<ActionResult<bool>> CheckOut([FromBody] MobileCheckOutRequest request)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null)
            return Unauthorized();

        try
        {
            var result = await _mediator.Send(new MobileCheckOutCommand
            {
                UserId = int.Parse(userIdClaim.Value),
                Latitude = request.Latitude,
                Longitude = request.Longitude,
                DeviceIdentifier = request.DeviceIdentifier,
                Notes = request.Notes
            });
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}

public class MobileCheckInRequest
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string DeviceIdentifier { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public class MobileCheckOutRequest
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string DeviceIdentifier { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
