using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.Queries;
using ERPSystem.Application.POS.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PosConfigsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PosConfigsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "PosConfig.View")]
    public async Task<ActionResult<List<PosConfigDto>>> GetAll([FromQuery] bool onlyActive = true)
    {
        int? userId = User.IsSystemAdmin() || User.HasPermission("Settings.Edit") ? null : User.GetUserId();
        return Ok(await _mediator.Send(new GetAllPosConfigsQuery { OnlyActive = onlyActive, UserId = userId }));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "PosConfig.View")]
    public async Task<ActionResult<PosConfigDto>> GetById(int id)
    {
        var result = await _mediator.Send(new GetPosConfigQuery { Id = id });
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "PosConfig.Create")]
    public async Task<ActionResult<int>> Create([FromBody] CreatePosConfigCommand command)
    {
        try
        {
            var id = await _mediator.Send(command);
            return Ok(new { Id = id });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "PosConfig.Edit")]
    public async Task<ActionResult<bool>> Update(int id, [FromBody] UpdatePosConfigCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
