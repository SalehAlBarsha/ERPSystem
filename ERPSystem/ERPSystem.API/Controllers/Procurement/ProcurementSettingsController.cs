using ERPSystem.Application.Procurement.Settings.Commands;
using ERPSystem.Application.Procurement.Settings.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProcurementSettingsController : ControllerBase
{
    private readonly IMediator _mediator;
    public ProcurementSettingsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "ProcurementSettings.View")]
    public async Task<IActionResult> Get()
    {
        return Ok(await _mediator.Send(new GetProcurementSettingsQuery()));
    }

    [HttpPut]
    [Authorize(Policy = "ProcurementSettings.Edit")]
    public async Task<IActionResult> Update([FromBody] UpdateProcurementSettingsCommand command)
    {
        try
        {
            await _mediator.Send(command);
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
