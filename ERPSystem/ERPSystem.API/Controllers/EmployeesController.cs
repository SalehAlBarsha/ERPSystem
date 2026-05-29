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

    [HttpGet("download-template")]
    [Authorize(Policy = "Employees.Create")]
    public async Task<IActionResult> DownloadTemplate()
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("الموظفين");

        // Write headers
        worksheet.Cell(1, 1).Value = "الرقم الوظيفي";
        worksheet.Cell(1, 2).Value = "الاسم الأول (عربي)";
        worksheet.Cell(1, 3).Value = "اسم العائلة (عربي)";
        worksheet.Cell(1, 4).Value = "الاسم الأول (إنجليزي)";
        worksheet.Cell(1, 5).Value = "اسم العائلة (إنجليزي)";
        worksheet.Cell(1, 6).Value = "القسم";
        worksheet.Cell(1, 7).Value = "المسمى الوظيفي";
        worksheet.Cell(1, 8).Value = "تاريخ التعيين";
        worksheet.Cell(1, 9).Value = "الراتب الأساسي";

        // Style headers
        var headerRange = worksheet.Range("A1:I1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        // Sample row
        worksheet.Cell(2, 1).Value = "EMP-001";
        worksheet.Cell(2, 2).Value = "صالح";
        worksheet.Cell(2, 3).Value = "الباشا";
        worksheet.Cell(2, 4).Value = "Saleh";
        worksheet.Cell(2, 5).Value = "Al-Basha";
        worksheet.Cell(2, 6).Value = "المبيعات";
        worksheet.Cell(2, 7).Value = "مدير المبيعات";
        worksheet.Cell(2, 8).Value = "2026-01-01";
        worksheet.Cell(2, 9).Value = 5000;

        // Create Lookups sheet for Dropdown values
        var lookupSheet = workbook.Worksheets.Add("Lookups");

        // Col A: Departments (NameAr)
        lookupSheet.Cell(1, 1).Value = "الأقسام";
        var depts = await _mediator.Send(new ERPSystem.Application.HR.Departments.Queries.GetDepartmentsQuery());
        int deptIndex = 2;
        foreach (var dept in depts)
        {
            lookupSheet.Cell(deptIndex++, 1).Value = dept.NameAr;
        }

        // Col B: Positions (TitleAr)
        lookupSheet.Cell(1, 2).Value = "المسميات الوظيفية";
        var positions = await _mediator.Send(new ERPSystem.Application.HR.Positions.Queries.GetPositionsQuery());
        int posIndex = 2;
        foreach (var pos in positions)
        {
            lookupSheet.Cell(posIndex++, 2).Value = pos.TitleAr;
        }

        // Hide lookupSheet
        lookupSheet.Visibility = ClosedXML.Excel.XLWorksheetVisibility.Hidden;

        // Apply validations to sheet 1
        for (int r = 2; r <= 100; r++)
        {
            if (deptIndex > 2)
            {
                worksheet.Cell(r, 6).CreateDataValidation().List($"Lookups!$A$2:$A${deptIndex - 1}", true);
            }
            if (posIndex > 2)
            {
                worksheet.Cell(r, 7).CreateDataValidation().List($"Lookups!$B$2:$B${posIndex - 1}", true);
            }
        }

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var content = stream.ToArray();

        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "EmployeesTemplate.xlsx");
    }
}
