using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.System.Commands;
using ERPSystem.Application.System.Queries;
using ERPSystem.Application.System.DTOs;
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
public class BranchesController : ControllerBase
{
    private readonly IMediator _mediator;
    public BranchesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<ActionResult<List<BranchDto>>> GetAll([FromQuery] bool onlyActive = true, [FromQuery] bool includeAll = false)
    {
        bool bypassRls = User.IsSystemAdmin() ||
            (includeAll && (User.HasPermission("Settings.View") || User.HasPermission("Settings.Edit") || User.HasPermission("Settings.Users")));
        int? userId = bypassRls ? null : User.GetUserId();
        return Ok(await _mediator.Send(new GetBranchesQuery { OnlyActive = onlyActive, UserId = userId }));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<BranchDto>> GetById(int id)
    {
        int? userId = User.IsSystemAdmin() ? null : User.GetUserId();
        var result = await _mediator.Send(new GetBranchByIdQuery { Id = id, UserId = userId });
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<ActionResult<int>> Create([FromBody] CreateBranchCommand command)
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
    [Authorize(Policy = "Settings.Edit")]
    public async Task<ActionResult<bool>> Update(int id, [FromBody] UpdateBranchCommand command)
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

    [HttpDelete("{id}")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<ActionResult<bool>> Delete(int id)
    {
        try
        {
            var result = await _mediator.Send(new DeleteBranchCommand { Id = id });
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
