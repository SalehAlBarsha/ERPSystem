using Microsoft.AspNetCore.RateLimiting;
using ClosedXML.Excel;
using ERPSystem.Application.Accounting.CostCenters;
using ERPSystem.Application.Accounting.CostCenters.Commands;
using ERPSystem.Application.Accounting.CostCenters.DTOs;
using ERPSystem.Application.Common.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CostCentersController : ControllerBase
{
    private readonly IMediator _mediator;
    public CostCentersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var result = await _mediator.Send(new GetCostCentersQuery());
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "CostCenters.Create")]
    public async Task<IActionResult> Create([FromBody] CreateCostCenterCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message, Inner = ex.InnerException?.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "CostCenters.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCostCenterCommand command)
    {
        try
        {
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "CostCenters.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeleteCostCenterCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("parse-excel")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    [Authorize(Policy = "CostCenters.Create")]
    public async Task<IActionResult> ParseExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الرجاء اختيار ملف صالح.");

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest("يجب أن يكون الملف بصيغة إكسيل (.xlsx).");

        try
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);

            var command = new ParseCostCentersExcelCommand
            {
                FileName = file.FileName,
                FileContent = ms.ToArray()
            };

            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("import-bulk")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    [Authorize(Policy = "CostCenters.Create")]
    public async Task<IActionResult> ImportBulk([FromBody] List<ParsedCostCenterDto> costCenters, [FromQuery] string? fileName = null)
    {
        if (costCenters == null || !costCenters.Any())
            return BadRequest("قائمة مراكز التكلفة فارغة.");

        var command = new ImportCostCentersBulkCommand
        {
            CostCenters = costCenters,
            FileName = fileName ?? "CostCentersImport.xlsx",
            ImportedBy = User.GetUsername() ?? "System"
        };

        var result = await _mediator.Send(command);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("download-template")]
    [Authorize(Policy = "CostCenters.View")]
    public async Task<IActionResult> DownloadTemplate()
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("مراكز التكلفة");
        worksheet.RightToLeft = true;

        worksheet.Cell(1, 1).Value = "رمز مركز التكلفة";
        worksheet.Cell(1, 2).Value = "الاسم (عربي)";
        worksheet.Cell(1, 3).Value = "الاسم (إنجليزي)";
        worksheet.Cell(1, 4).Value = "رمز المركز الأب";
        worksheet.Cell(1, 5).Value = "نشط؟";

        var headerRange = worksheet.Range("A1:E1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = XLColor.White;

        // Sample rows
        worksheet.Cell(2, 1).Value = "CC-01";
        worksheet.Cell(2, 2).Value = "الإدارة العامة";
        worksheet.Cell(2, 3).Value = "General Management";
        worksheet.Cell(2, 4).Value = "";
        worksheet.Cell(2, 5).Value = "نعم";

        worksheet.Cell(3, 1).Value = "CC-0101";
        worksheet.Cell(3, 2).Value = "فرع بنغازي";
        worksheet.Cell(3, 3).Value = "Benghazi Branch";
        worksheet.Cell(3, 4).Value = "CC-01";
        worksheet.Cell(3, 5).Value = "نعم";

        // Lookups sheet
        var lookupSheet = workbook.Worksheets.Add("Lookups");
        lookupSheet.Cell(1, 1).Value = "نعم/لا";
        lookupSheet.Cell(2, 1).Value = "نعم";
        lookupSheet.Cell(3, 1).Value = "لا";

        var existingCenters = await _mediator.Send(new GetCostCentersQuery());
        lookupSheet.Cell(1, 2).Value = "المراكز الحالية";
        int idx = 2;
        foreach (var cc in existingCenters.Where(c => c.IsActive))
        {
            lookupSheet.Cell(idx++, 2).Value = cc.Code;
        }

        lookupSheet.Visibility = XLWorksheetVisibility.Hidden;

        for (int r = 2; r <= 200; r++)
        {
            worksheet.Cell(r, 5).CreateDataValidation().List("Lookups!$A$2:$A$3", true);
            if (idx > 2)
            {
                worksheet.Cell(r, 4).CreateDataValidation().List($"Lookups!$B$2:$B${idx - 1}", true);
            }
        }

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "CostCentersTemplate.xlsx");
    }

    [HttpGet("export-excel")]
    [Authorize(Policy = "CostCenters.View")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    public async Task<IActionResult> ExportExcel()
    {
        var centers = await _mediator.Send(new GetCostCentersQuery());
        var byId = centers.ToDictionary(c => c.Id);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("مراكز التكلفة");
        ws.RightToLeft = true;

        var headers = new[] { "الرمز", "الاسم (عربي)", "الاسم (إنجليزي)", "رمز المركز الأب", "الحالة" };
        for (int i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        var hr = ws.Range("A1:E1");
        hr.Style.Font.Bold = true;
        hr.Style.Fill.BackgroundColor = XLColor.FromHtml("#3f51b5");
        hr.Style.Font.FontColor = XLColor.White;

        int row = 2;
        foreach (var cc in centers)
        {
            ws.Cell(row, 1).Value = cc.Code;
            ws.Cell(row, 2).Value = cc.NameAr;
            ws.Cell(row, 3).Value = cc.NameEn;
            ws.Cell(row, 4).Value = cc.ParentId.HasValue && byId.TryGetValue(cc.ParentId.Value, out var parent) ? parent.Code : "";
            ws.Cell(row, 5).Value = cc.IsActive ? "نشط" : "غير نشط";
            row++;
        }

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"CostCenters_{DateTime.Now:yyyyMMdd}.xlsx");
    }
}
