using ERPSystem.Application.HR.Attendance.Commands;
using ERPSystem.Application.HR.Attendance.Queries;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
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
    [Authorize(Policy = "Attendance.View")]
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
    [Authorize(Policy = "Attendance.View")]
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
    [Authorize(Policy = "Attendance.Edit")]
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

    [HttpGet("corrections")]
    [Authorize(Policy = "Attendance.View")]
    public async Task<ActionResult<List<AttendanceCorrection>>> GetCorrections([FromQuery] int? employeeId, [FromQuery] LeaveStatus? status, [FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate)
    {
        return Ok(await _mediator.Send(new GetAttendanceCorrectionsQuery
        {
            EmployeeId = employeeId,
            Status = status,
            StartDate = startDate,
            EndDate = endDate
        }));
    }

    [HttpPost("corrections")]
    public async Task<ActionResult<int>> CreateCorrection([FromBody] CreateAttendanceCorrectionCommand command)
    {
        try
        {
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("corrections/{id}/status")]
    [Authorize(Policy = "Attendance.Edit")]
    public async Task<ActionResult<bool>> UpdateCorrectionStatus(int id, [FromBody] UpdateAttendanceCorrectionStatusRequest request)
    {
        try
        {
            var result = await _mediator.Send(new UpdateAttendanceCorrectionStatusCommand
            {
                Id = id,
                Status = request.Status,
                Notes = request.Notes,
                ApprovedByUsername = User.Identity?.Name ?? "admin"
            });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}

public class UpdateAttendanceCorrectionStatusRequest
{
    public LeaveStatus Status { get; set; }
    public string? Notes { get; set; }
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
