using ERPSystem.Application.HR.Employees.Commands;
using ERPSystem.Application.HR.Employees.Queries;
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
[Authorize]
public class EmployeesController : ControllerBase
{
    private readonly IMediator _mediator;

    public EmployeesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<Employee>>> GetAll()
    {
        return Ok(await _mediator.Send(new GetEmployeesQuery()));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Employee>> GetById(int id)
    {
        var employee = await _mediator.Send(new GetEmployeeByIdQuery { Id = id });
        if (employee == null)
            return NotFound();

        return Ok(employee);
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create([FromBody] CreateEmployeeCommand command)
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
    public async Task<ActionResult> Update(int id, [FromBody] UpdateEmployeeCommand command)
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
    public async Task<ActionResult> Delete(int id)
    {
        var success = await _mediator.Send(new DeleteEmployeeCommand { Id = id });
        if (!success)
            return NotFound();

        return NoContent();
    }

    [HttpPut("{id}/contract")]
    public async Task<ActionResult> UpdateContract(int id, [FromBody] UpdateEmployeeContractCommand command)
    {
        if (id != command.EmployeeId)
            return BadRequest();

        var success = await _mediator.Send(command);
        if (!success)
            return NotFound();

        return NoContent();
    }
}
