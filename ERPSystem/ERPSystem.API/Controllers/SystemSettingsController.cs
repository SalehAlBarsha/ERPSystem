using ERPSystem.Application.System.Settings.Commands;
using ERPSystem.Application.System.Settings.Queries;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Settings.View")]
public class SystemSettingsController : ControllerBase
{
    private readonly IMediator _mediator;

    // Public settings safe to expose without authentication
    private static readonly HashSet<string> PublicSettingKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "CompanyNameAr", "CompanyNameEn", "LogoUrl"
    };

    public SystemSettingsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get all settings (requires authentication with Settings.View permission)
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<SystemSetting>>> GetAll([FromQuery] string? group = null)
    {
        var settings = await _mediator.Send(new GetSystemSettingsQuery { Group = group });
        return Ok(settings);
    }

    /// <summary>
    /// Get only public settings (company name, logo) - accessible without authentication for login screen
    /// </summary>
    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<ActionResult<List<SystemSetting>>> GetPublic()
    {
        var settings = await _mediator.Send(new GetSystemSettingsQuery { Group = "General" });
        var publicSettings = settings.Where(s => PublicSettingKeys.Contains(s.Key)).ToList();
        return Ok(publicSettings);
    }

    [HttpPut]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<ActionResult> Update([FromBody] UpdateSystemSettingsCommand command)
    {
        await _mediator.Send(command);
        return NoContent();
    }
}
