using ERPSystem.Application.HR.Employees.Commands;
using ERPSystem.Application.HR.Employees.Queries;
using ERPSystem.Application.HR.Employees.DTOs;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Employees.View")]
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

    [HttpGet("paged")]
    public async Task<ActionResult<ERPSystem.Application.Common.Models.PagedResult<Employee>>> GetPaged([FromQuery] GetEmployeesPagedQuery query)
    {
        return Ok(await _mediator.Send(query));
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
    [Authorize(Policy = "Employees.Create")]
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
    [Authorize(Policy = "Employees.Edit")]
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
    [Authorize(Policy = "Employees.Delete")]
    public async Task<ActionResult> Delete(int id)
    {
        var success = await _mediator.Send(new DeleteEmployeeCommand { Id = id });
        if (!success)
            return NotFound();

        return NoContent();
    }

    [HttpPut("{id}/contract")]
    [Authorize(Policy = "Employees.Edit")]
    public async Task<ActionResult> UpdateContract(int id, [FromBody] UpdateEmployeeContractCommand command)
    {
        if (id != command.EmployeeId)
            return BadRequest();

        var success = await _mediator.Send(command);
        if (!success)
            return NotFound();

        return NoContent();
    }

    [HttpPut("{id}/position")]
    [Authorize(Policy = "Employees.Edit")]
    public async Task<ActionResult> ChangePosition(int id, [FromBody] ChangeEmployeePositionCommand command)
    {
        if (id != command.EmployeeId)
            return BadRequest();

        var success = await _mediator.Send(command);
        if (!success)
            return NotFound();

        return NoContent();
    }
    [HttpPost("import")]
    [Authorize(Policy = "Employees.Create")]
    public async Task<ActionResult<ImportEmployeesResult>> Import(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "الرجاء اختيار ملف صالح." });
        }

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "يجب أن يكون الملف بصيغة إكسيل (.xlsx)." });
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        
        var command = new ImportEmployeesCommand
        {
            FileName = file.FileName,
            FileContent = ms.ToArray()
        };

        var result = await _mediator.Send(command);
        
        if (!result.Success && result.ImportedCount == 0)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpPost("parse-excel")]
    [Authorize(Policy = "Employees.Create")]
    public async Task<ActionResult<List<ParsedEmployeeDto>>> ParseExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { message = "الرجاء اختيار ملف صالح." });
        }

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "يجب أن يكون الملف بصيغة إكسيل (.xlsx)." });
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        
        var command = new ParseEmployeesExcelCommand
        {
            FileName = file.FileName,
            FileContent = ms.ToArray()
        };

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("import-bulk")]
    [Authorize(Policy = "Employees.Create")]
    public async Task<ActionResult<ImportEmployeesResult>> ImportBulk([FromBody] List<ParsedEmployeeDto> employees)
    {
        if (employees == null || employees.Count == 0)
        {
            return BadRequest(new { message = "قائمة الموظفين فارغة." });
        }

        var command = new ImportEmployeesBulkCommand
        {
            Employees = employees
        };

        var result = await _mediator.Send(command);
        
        if (!result.Success && result.ImportedCount == 0)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpGet("export")]
    [Authorize(Policy = "Employees.View")]
    public async Task<IActionResult> Export([FromQuery] ExportEmployeesQuery query)
    {
        var fileContent = await _mediator.Send(query);
        return File(fileContent, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Employees.xlsx");
    }
}
