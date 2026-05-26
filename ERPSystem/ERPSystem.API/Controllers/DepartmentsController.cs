using ERPSystem.Application.HR.Departments.Commands;
using ERPSystem.Application.HR.Departments.Queries;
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
public class DepartmentsController : ControllerBase
{
    private readonly IMediator _mediator;

    public DepartmentsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<Department>>> GetAll()
    {
        return Ok(await _mediator.Send(new GetDepartmentsQuery()));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Department>> GetById(int id)
    {
        var department = await _mediator.Send(new GetDepartmentByIdQuery { Id = id });
        if (department == null)
            return NotFound();

        return Ok(department);
    }

    [HttpPost]
    [Authorize(Policy = "Employees.Edit")]
    public async Task<ActionResult<int>> Create([FromBody] CreateDepartmentCommand command)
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
    public async Task<ActionResult> Update(int id, [FromBody] UpdateDepartmentCommand command)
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
            var success = await _mediator.Send(new DeleteDepartmentCommand { Id = id });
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
