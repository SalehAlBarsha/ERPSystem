using Microsoft.AspNetCore.RateLimiting;
using ClosedXML.Excel;
using ERPSystem.Application.Accounting.Accounts.Queries;
using ERPSystem.Application.Accounting.CustomerCategories.Queries;
using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Accounting.Customers.Commands;
using ERPSystem.Application.Accounting.Customers.DTOs;
using ERPSystem.Application.Common.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CustomersController : ControllerBase
{
    private readonly IMediator _mediator;
    public CustomersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var query = new GetCustomersQuery();
        if (!User.IsSystemAdmin())
        {
            query.UserId = User.GetUserIdString();
        }
        return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Authorize(Policy = "Customers.Create")]
    public async Task<IActionResult> Create([FromBody] CreateCustomerCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Customers.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCustomerCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Customers.Delete")]
    public async Task<IActionResult> Delete(int id, [FromQuery] bool permanent = false)
    {
        try
        {
            var cmd = new DeleteCustomerCommand { Id = id, Permanent = permanent };
            var success = await _mediator.Send(cmd);
            if (!success) return BadRequest(new { Error = "Cannot delete: account has related transactions or not found." });
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("{id}/statement")]
    [Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetStatement(int id, [FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        var query = new GetCustomerStatementQuery
        {
            CustomerId = id,
            FromDate = fromDate,
            ToDate = toDate,
            CostCenterId = costCenterId,
            CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        try { return Ok(await _mediator.Send(query)); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("balances")]
    [Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetBalances([FromQuery] int? categoryId, [FromQuery] int? costCenterId, [FromQuery] bool onlyWithBalance = false)
    {
        var query = new GetCustomerBalancesQuery
        {
            CategoryId = categoryId,
            CostCenterId = costCenterId,
            OnlyWithBalance = onlyWithBalance,
            UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("trial-balance")]
    [Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetTrialBalance([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId, [FromQuery] int? categoryId)
    {
        var query = new GetCustomerTrialBalanceQuery
        {
            FromDate = fromDate,
            ToDate = toDate,
            CostCenterId = costCenterId,
            CategoryId = categoryId,
            UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("aging")]
    [Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetAging([FromQuery] DateTime asOfDate, [FromQuery] AgingMode mode, [FromQuery] int? categoryId)
    {
        var query = new GetCustomerAgingQuery
        {
            AsOfDate = asOfDate,
            Mode = mode,
            CategoryId = categoryId,
            UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpPost("parse-excel")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    [Authorize(Policy = "Customers.Create")]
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

            var command = new ParseCustomersExcelCommand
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
    [Authorize(Policy = "Customers.Create")]
    public async Task<IActionResult> ImportBulk([FromBody] List<ParsedCustomerDto> customers, [FromQuery] string? fileName = null)
    {
        if (customers == null || !customers.Any())
            return BadRequest("قائمة العملاء فارغة.");

        var command = new ImportCustomersBulkCommand
        {
            Customers = customers,
            FileName = fileName ?? "CustomersImport.xlsx",
            ImportedBy = User.GetUsername() ?? "System"
        };

        var result = await _mediator.Send(command);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("download-template")]
    [Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> DownloadTemplate()
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("العملاء");
        worksheet.RightToLeft = true;

        var headers = new[]
        {
            "رمز العميل (اختياري)",
            "اسم العميل (عربي)",
            "اسم العميل (إنجليزي)",
            "رقم الجوال",
            "رقم جوال بديل",
            "البريد الإلكتروني",
            "العنوان",
            "الرقم الضريبي",
            "رقم الهوية",
            "تصنيف العميل",
            "رمز الحساب المحاسبي",
            "الحد الائتماني",
            "نقاط الولاء",
            "نشط؟"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            worksheet.Cell(1, i + 1).Value = headers[i];
        }

        var headerRange = worksheet.Range("A1:N1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = XLColor.White;

        // Sample row
        worksheet.Cell(2, 1).Value = "C000001";
        worksheet.Cell(2, 2).Value = "شركة الأفق للتجارة";
        worksheet.Cell(2, 3).Value = "Al-Ofuq Trading Co.";
        worksheet.Cell(2, 4).Value = "0910000000";
        worksheet.Cell(2, 5).Value = "";
        worksheet.Cell(2, 6).Value = "info@example.com";
        worksheet.Cell(2, 7).Value = "بنغازي";
        worksheet.Cell(2, 8).Value = "";
        worksheet.Cell(2, 9).Value = "";
        worksheet.Cell(2, 10).Value = "";
        worksheet.Cell(2, 11).Value = "";
        worksheet.Cell(2, 12).Value = 10000;
        worksheet.Cell(2, 13).Value = 0;
        worksheet.Cell(2, 14).Value = "نعم";

        var lookupSheet = workbook.Worksheets.Add("Lookups");
        lookupSheet.Cell(1, 1).Value = "نعم/لا";
        lookupSheet.Cell(2, 1).Value = "نعم";
        lookupSheet.Cell(3, 1).Value = "لا";

        var categories = await _mediator.Send(new GetCustomerCategoriesQuery());
        lookupSheet.Cell(1, 2).Value = "تصنيفات العملاء";
        int catIdx = 2;
        foreach (var cat in categories.Where(c => c.IsActive))
        {
            lookupSheet.Cell(catIdx++, 2).Value = cat.NameAr;
        }

        var accQuery = new GetAccountsQuery();
        if (!User.IsSystemAdmin()) accQuery.UserId = User.GetUserIdString();
        var accounts = await _mediator.Send(accQuery);
        lookupSheet.Cell(1, 3).Value = "الحسابات الفرعية";
        int accIdx = 2;
        foreach (var acc in accounts.Where(a => !a.IsSummary && a.IsActive))
        {
            lookupSheet.Cell(accIdx++, 3).Value = acc.AccountCode;
        }

        lookupSheet.Visibility = XLWorksheetVisibility.Hidden;

        for (int r = 2; r <= 200; r++)
        {
            worksheet.Cell(r, 14).CreateDataValidation().List("Lookups!$A$2:$A$3", true);
            if (catIdx > 2)
                worksheet.Cell(r, 10).CreateDataValidation().List($"Lookups!$B$2:$B${catIdx - 1}", true);
            if (accIdx > 2)
                worksheet.Cell(r, 11).CreateDataValidation().List($"Lookups!$C$2:$C${accIdx - 1}", true);
        }

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "CustomersTemplate.xlsx");
    }

    [HttpGet("export-excel")]
    [Authorize(Policy = "Customers.View")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    public async Task<IActionResult> ExportExcel()
    {
        var query = new GetCustomersQuery();
        if (!User.IsSystemAdmin()) query.UserId = User.GetUserIdString();
        var customers = await _mediator.Send(query);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("العملاء");
        ws.RightToLeft = true;

        var headers = new[] { "الرمز", "الاسم (عربي)", "الاسم (إنجليزي)", "الجوال", "البريد الإلكتروني", "التصنيف", "رمز الحساب", "الحد الائتماني", "الرصيد", "الحالة" };
        for (int i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        var hr = ws.Range("A1:J1");
        hr.Style.Font.Bold = true;
        hr.Style.Fill.BackgroundColor = XLColor.FromHtml("#3f51b5");
        hr.Style.Font.FontColor = XLColor.White;

        int row = 2;
        foreach (var c in customers)
        {
            ws.Cell(row, 1).Value = c.Code;
            ws.Cell(row, 2).Value = c.NameAr;
            ws.Cell(row, 3).Value = c.NameEn;
            ws.Cell(row, 4).Value = c.Phone ?? "";
            ws.Cell(row, 5).Value = c.Email ?? "";
            ws.Cell(row, 6).Value = c.CategoryName ?? "";
            ws.Cell(row, 7).Value = c.AccountCode ?? "";
            ws.Cell(row, 8).Value = c.CreditLimit;
            ws.Cell(row, 9).Value = c.Balance;
            ws.Cell(row, 10).Value = c.IsActive ? "نشط" : "غير نشط";
            row++;
        }

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Customers_{DateTime.Now:yyyyMMdd}.xlsx");
    }
}
