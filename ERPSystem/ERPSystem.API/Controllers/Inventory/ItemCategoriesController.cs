using ERPSystem.Application.Inventory.ItemCategories.Commands;
using ERPSystem.Application.Inventory.ItemCategories.Queries;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/item-categories")]
[Authorize]
public class ItemCategoriesController : ControllerBase
{
    private readonly IMediator _mediator;
    public ItemCategoriesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "ItemCategories.View")]
    public async Task<IActionResult> Get()
        => Ok(await _mediator.Send(new GetItemCategoriesQuery()));

    [HttpGet("{id}")]
    [Authorize(Policy = "ItemCategories.View")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetItemCategoryByIdQuery { Id = id });
        return result != null ? Ok(result) : NotFound();
    }

    [HttpPost]
    [Authorize(Policy = "ItemCategories.Create")]
    public async Task<IActionResult> Create([FromBody] CreateItemCategoryCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "ItemCategories.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemCategoryCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "ItemCategories.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteItemCategoryCommand { Id = id });
            if (!success) return NotFound();
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("parse-excel")]
    [Authorize(Policy = "ItemCategories.Create")]
    public async Task<IActionResult> ParseExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الرجاء اختيار ملف صالح.");

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest("يجب أن يكون الملف بصيغة إكسيل (.xlsx).");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);

        var command = new ParseItemCategoriesExcelCommand
        {
            FileName = file.FileName,
            FileContent = ms.ToArray()
        };

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("import-bulk")]
    [Authorize(Policy = "ItemCategories.Create")]
    public async Task<IActionResult> ImportBulk([FromBody] List<ParsedItemCategoryDto> categories)
    {
        if (categories == null || !categories.Any())
            return BadRequest("قائمة التصنيفات فارغة.");

        var command = new ImportItemCategoriesBulkCommand { Categories = categories };
        var result = await _mediator.Send(command);
        
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("download-template")]
    [Authorize(Policy = "ItemCategories.View")]
    public async Task<IActionResult> DownloadTemplate()
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("التصنيفات");
        
        // Write headers
        worksheet.Cell(1, 1).Value = "كود التصنيف";
        worksheet.Cell(1, 2).Value = "الاسم العربي";
        worksheet.Cell(1, 3).Value = "الاسم الإنجليزي";
        worksheet.Cell(1, 4).Value = "كود التصنيف الأب";
        worksheet.Cell(1, 5).Value = "نشط";
        
        // Style headers
        var headerRange = worksheet.Range("A1:E1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
        
        // Add sample row
        worksheet.Cell(2, 1).Value = "CAT-001";
        worksheet.Cell(2, 2).Value = "إلكترونيات";
        worksheet.Cell(2, 3).Value = "Electronics";
        worksheet.Cell(2, 4).Value = "";
        worksheet.Cell(2, 5).Value = "نعم";
        
        worksheet.Cell(3, 1).Value = "CAT-002";
        worksheet.Cell(3, 2).Value = "هواتف ذكية";
        worksheet.Cell(3, 3).Value = "Smartphones";
        worksheet.Cell(3, 4).Value = "CAT-001";
        worksheet.Cell(3, 5).Value = "نعم";

        // Create Lookups sheet for Dropdown values
        var lookupSheet = workbook.Worksheets.Add("Lookups");
        lookupSheet.Cell(1, 1).Value = "نشط";
        lookupSheet.Cell(2, 1).Value = "نعم";
        lookupSheet.Cell(3, 1).Value = "لا";
        
        // Get existing categories to populate parent code dropdown
        var categories = await _mediator.Send(new GetItemCategoriesQuery());
        lookupSheet.Cell(1, 2).Value = "كود الأب";
        int index = 2;
        foreach (var cat in categories)
        {
            lookupSheet.Cell(index++, 2).Value = cat.Code;
        }

        // Hide lookupSheet
        lookupSheet.Visibility = ClosedXML.Excel.XLWorksheetVisibility.Hidden;
        
        // Apply validations to sheet 1
        for (int r = 2; r <= 100; r++)
        {
            worksheet.Cell(r, 5).CreateDataValidation().List("Lookups!$A$2:$A$3", true);
            if (index > 2)
            {
                worksheet.Cell(r, 4).CreateDataValidation().List($"Lookups!$B$2:$B${index - 1}", true);
            }
        }
        
        worksheet.Columns().AdjustToContents();
        
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var content = stream.ToArray();
        
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ItemCategoriesTemplate.xlsx");
    }
}
