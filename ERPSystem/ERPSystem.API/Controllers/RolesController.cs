using ERPSystem.Application.Identity.Roles.Commands;
using ERPSystem.Application.Identity.Roles.Queries;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Settings.Roles")]
public class RolesController : ControllerBase
{
    private readonly IMediator _mediator;

    public RolesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<AppRole>>> GetAll()
    {
        return Ok(await _mediator.Send(new GetRolesQuery()));
    }
    
    [HttpGet("permissions")]
    public async Task<ActionResult<List<Permission>>> GetPermissions()
    {
        return Ok(await _mediator.Send(new GetPermissionsQuery()));
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create([FromBody] CreateRoleCommand command)
    {
        var id = await _mediator.Send(command);
        return Ok(id);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult> Update(int id, [FromBody] UpdateRoleCommand command)
    {
        if (id != command.Id)
            return BadRequest();

        var success = await _mediator.Send(command);
        if (!success)
            return NotFound("Role not found or cannot be modified.");

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> Delete(int id)
    {
        var success = await _mediator.Send(new DeleteRoleCommand { Id = id });
        if (!success)
            return NotFound("Role not found or cannot be deleted.");

        return NoContent();
    }
}
