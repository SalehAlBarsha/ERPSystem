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
        try
        {
            var id = await _mediator.Send(command);
            return Ok(id);
        }
        catch (System.Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult> Update(int id, [FromBody] UpdateUserCommand command)
    {
        if (id != command.Id)
            return BadRequest(new { message = "عدم تطابق المعرّف." });

        try
        {
            var success = await _mediator.Send(command);
            if (!success)
                return NotFound();

            return NoContent();
        }
        catch (System.Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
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
        var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        int.TryParse(currentUserIdStr, out int currentUserId);

        var success = await _mediator.Send(new DeleteUserCommand { Id = id, CurrentUserId = currentUserId });
        if (!success)
            return BadRequest(new { message = "لا يمكن حذف هذا المستخدم. قد يكون المستخدم الحالي أو آخر مدير نظام." });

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

    [HttpPost("{id}/pos-pin")]
    public async Task<ActionResult> SetPosPin(int id, [FromBody] ERPSystem.Application.POS.Commands.SetUserPosPinCommand command)
    {
        try
        {
            command.UserId = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (System.Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
