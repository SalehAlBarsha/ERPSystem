using ERPSystem.Application.System.Settings.Commands;
using ERPSystem.Application.System.Settings.Queries;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Settings.View")] // Require authentication by default
public class SystemSettingsController : ControllerBase
{
    private readonly IMediator _mediator;

    public SystemSettingsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [AllowAnonymous] // Might need anonymous access for Logo or Company Name on login screen
    public async Task<ActionResult<List<SystemSetting>>> GetAll([FromQuery] string? group = null)
    {
        var settings = await _mediator.Send(new GetSystemSettingsQuery { Group = group });
        return Ok(settings);
    }

    [HttpPut]
    [Authorize]
    public async Task<ActionResult> Update([FromBody] UpdateSystemSettingsCommand command)
    {
        await _mediator.Send(command);
        return NoContent();
    }
}
