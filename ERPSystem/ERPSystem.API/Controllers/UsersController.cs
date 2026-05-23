using ERPSystem.Application.Identity.Users.Commands;
using ERPSystem.Application.Identity.Users.Queries;
using ERPSystem.Domain.Identity.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Settings.Users")]
public class UsersController : ControllerBase
{
    private readonly IMediator _mediator;

    public UsersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<AppUser>>> GetAll()
    {
        return Ok(await _mediator.Send(new GetUsersQuery()));
    }

    [HttpGet("paged")]
    public async Task<ActionResult<UsersPagedResultDto>> GetPaged(
        [FromQuery] string? searchString = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        var query = new GetUsersPagedQuery
        {
            SearchString = searchString,
            Page = page,
            PageSize = pageSize
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create([FromBody] CreateUserCommand command)
    {
        var id = await _mediator.Send(command);
        return Ok(id);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult> Update(int id, [FromBody] UpdateUserCommand command)
    {
        if (id != command.Id)
            return BadRequest();

        var success = await _mediator.Send(command);
        if (!success)
            return NotFound();

        return NoContent();
    }

    [HttpPut("{id}/roles")]
    public async Task<ActionResult> UpdateRoles(int id, [FromBody] List<int> roleIds)
    {
        var command = new UpdateUserRolesCommand
        {
            UserId = id,
            RoleIds = roleIds
        };

        var success = await _mediator.Send(command);
        if (!success)
            return NotFound();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> Delete(int id)
    {
        var success = await _mediator.Send(new DeleteUserCommand { Id = id });
        if (!success)
            return NotFound();

        return NoContent();
    }

    [HttpPut("change-password")]
    public async Task<ActionResult> ChangePassword([FromBody] ChangePasswordCommand command)
    {
        var userIdString = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            return Unauthorized();

        command.UserId = userId;
        
        var success = await _mediator.Send(command);
        if (!success)
            return BadRequest(new { message = "كلمة المرور الحالية غير صحيحة أو المستخدم غير موجود." });

        return Ok();
    }
}
