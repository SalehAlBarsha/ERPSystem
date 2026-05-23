using ERPSystem.Application.Identity.Users.Commands;
using ERPSystem.Application.Identity.Users.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Settings.Users")]
public class UserPermissionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public UserPermissionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("{userId}")]
    public async Task<ActionResult<UserPermissionsDto>> GetUserPermissions(string userId)
    {
        var result = await _mediator.Send(new GetUserPermissionsQuery { UserId = userId });
        return Ok(result);
    }

    [HttpPut("{userId}")]
    public async Task<ActionResult> UpdateUserPermissions(string userId, [FromBody] UpdateUserPermissionsCommand command)
    {
        if (userId != command.UserId)
            return BadRequest("User ID mismatch");

        var success = await _mediator.Send(command);
        if (!success)
            return BadRequest("Failed to update user permissions");

        return NoContent();
    }
}
