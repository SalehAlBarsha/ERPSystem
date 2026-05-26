using ERPSystem.Application.HR.BiometricDevices.Commands;
using ERPSystem.Application.HR.BiometricDevices.Queries;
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
[Authorize(Policy = "Attendance.View")]
public class BiometricDevicesController : ControllerBase
{
    private readonly IMediator _mediator;

    public BiometricDevicesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<BiometricDevice>>> GetAll()
    {
        return Ok(await _mediator.Send(new GetBiometricDevicesQuery()));
    }

    [HttpPost]
    [Authorize(Policy = "Attendance.Edit")]
    public async Task<ActionResult<int>> Create([FromBody] CreateBiometricDeviceCommand command)
    {
        try
        {
            var id = await _mediator.Send(command);
            return Ok(id);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Attendance.Edit")]
    public async Task<ActionResult<bool>> Update(int id, [FromBody] UpdateBiometricDeviceCommand command)
    {
        if (id != command.Id)
        {
            return BadRequest(new { message = "معرف الجهاز غير متطابق." });
        }

        try
        {
            return Ok(await _mediator.Send(command));
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Attendance.Edit")]
    public async Task<ActionResult<bool>> Delete(int id)
    {
        try
        {
            return Ok(await _mediator.Send(new DeleteBiometricDeviceCommand { Id = id }));
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id}/sync")]
    [Authorize(Policy = "Attendance.Edit")]
    public async Task<ActionResult<bool>> Sync(int id)
    {
        try
        {
            var result = await _mediator.Send(new SyncBiometricDeviceCommand { Id = id });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
