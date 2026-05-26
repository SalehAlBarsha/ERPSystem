using ERPSystem.Application.HR.Positions.Commands;
using ERPSystem.Application.HR.Positions.Queries;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Employees.View")]
public class PositionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public PositionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<Position>>> GetAll()
    {
        return Ok(await _mediator.Send(new GetPositionsQuery()));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Position>> GetById(int id)
    {
        var position = await _mediator.Send(new GetPositionByIdQuery { Id = id });
        if (position == null)
            return NotFound();

        return Ok(position);
    }

    [HttpPost]
    [Authorize(Policy = "Employees.Edit")]
    public async Task<ActionResult<int>> Create([FromBody] CreatePositionCommand command)
    {
        try
        {
            var id = await _mediator.Send(command);
            return Ok(id);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Employees.Edit")]
    public async Task<ActionResult> Update(int id, [FromBody] UpdatePositionCommand command)
    {
        if (id != command.Id)
            return BadRequest();

        try
        {
            var success = await _mediator.Send(command);
            if (!success)
                return NotFound();

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Employees.Edit")]
    public async Task<ActionResult> Delete(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeletePositionCommand { Id = id });
            if (!success)
                return NotFound();

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
