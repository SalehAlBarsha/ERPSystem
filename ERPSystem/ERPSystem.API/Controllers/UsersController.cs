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
[Authorize]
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

    [HttpDelete("{id}")]
    public async Task<ActionResult> Delete(int id)
    {
        var success = await _mediator.Send(new DeleteUserCommand { Id = id });
        if (!success)
            return NotFound();

        return NoContent();
    }
}
