using ERPSystem.Application.HR.EmployeeDocuments.Commands;
using ERPSystem.Application.HR.EmployeeDocuments.Queries;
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
public class EmployeeDocumentsController : ControllerBase
{
    private readonly IMediator _mediator;

    public EmployeeDocumentsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<EmployeeDocument>>> Get([FromQuery] int? employeeId)
    {
        return Ok(await _mediator.Send(new GetEmployeeDocumentsQuery { EmployeeId = employeeId }));
    }

    [HttpPost]
    [Authorize(Policy = "Employees.Create")]
    public async Task<ActionResult<int>> Create([FromBody] CreateEmployeeDocumentCommand command)
    {
        try
        {
            var id = await _mediator.Send(command);
            return Ok(id);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Employees.Edit")]
    public async Task<ActionResult> Update(int id, [FromBody] UpdateEmployeeDocumentCommand command)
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
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Employees.Delete")]
    public async Task<ActionResult> Delete(int id)
    {
        var success = await _mediator.Send(new DeleteEmployeeDocumentCommand { Id = id });
        if (!success)
            return NotFound();

        return NoContent();
    }
}
