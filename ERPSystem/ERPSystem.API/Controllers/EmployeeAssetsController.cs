using ERPSystem.Application.HR.EmployeeAssets.Commands;
using ERPSystem.Application.HR.EmployeeAssets.Queries;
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
public class EmployeeAssetsController : ControllerBase
{
    private readonly IMediator _mediator;

    public EmployeeAssetsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<EmployeeAsset>>> Get([FromQuery] int? employeeId)
    {
        return Ok(await _mediator.Send(new GetEmployeeAssetsQuery { EmployeeId = employeeId }));
    }

    [HttpPost]
    [Authorize(Policy = "Employees.Create")]
    public async Task<ActionResult<int>> Create([FromBody] CreateEmployeeAssetCommand command)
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
    public async Task<ActionResult> Update(int id, [FromBody] UpdateEmployeeAssetCommand command)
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
        var success = await _mediator.Send(new DeleteEmployeeAssetCommand { Id = id });
        if (!success)
            return NotFound();

        return NoContent();
    }
}
