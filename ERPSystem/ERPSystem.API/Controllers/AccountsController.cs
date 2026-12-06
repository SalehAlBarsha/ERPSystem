using ERPSystem.Application.Accounting.Accounts.Commands;
using ERPSystem.Application.Accounting.Accounts.Queries;
using ERPSystem.Application.Accounting.Accounts.DTOs;
using ERPSystem.Application.Common.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AccountsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AccountsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetAccounts([FromQuery] bool includeAllForSettings = false)
    {
        var query = new GetAccountsQuery();
        bool canBypassRls = User.IsSystemAdmin()
            || (includeAllForSettings && (User.HasPermission("Settings.View") || User.HasPermission("Settings.Edit") || User.HasPermission("Settings.Users")));
        if (!canBypassRls)
        {
            query.UserId = User.GetUserIdString();
        }
        var accounts = await _mediator.Send(query);
        return Ok(accounts);
    }

    [HttpPost]
    [Authorize(Policy = "Accounts.Create")]
    public async Task<IActionResult> CreateAccount([FromBody] CreateAccountCommand command)
    {
        try
        {
            var accountId = await _mediator.Send(command);
            return Ok(new { Id = accountId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("next-code/{parentId}")]
    [Authorize(Policy = "Accounts.View")]
    public async Task<IActionResult> GetNextAccountCode(int parentId)
    {
        var query = new GetAccountsQuery();
        if (!User.IsSystemAdmin())
        {
            query.UserId = User.GetUserIdString();
        }
        var accounts = (await _mediator.Send(query)).ToList();
        var parent = accounts.FirstOrDefault(a => a.Id == parentId);
        if (parent == null)
            return NotFound("الحساب الأب غير موجود");

        var children = accounts
            .Where(a => a.ParentAccountId == parentId)
            .ToList();

        int nextNumber = 1;
        if (children.Any())
        {
            var maxSuffix = children
                .Select(c => c.AccountCode.StartsWith(parent.AccountCode)
                    ? c.AccountCode.Substring(parent.AccountCode.Length)
                    : c.AccountCode)
                .Where(s => int.TryParse(s, out _))
                .Select(s => int.Parse(s))
                .DefaultIfEmpty(0)
                .Max();
            nextNumber = maxSuffix + 1;
        }

        var nextCode = parent.AccountCode + nextNumber.ToString("D2");
        return Ok(new { NextCode = nextCode });
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Accounts.Edit")]
    public async Task<IActionResult> UpdateAccount(int id, [FromBody] UpdateAccountCommand command)
    {
        try
        {
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Accounts.Delete")]
    public async Task<IActionResult> DeleteAccount(int id)
    {
        try
        {
            await _mediator.Send(new DeleteAccountCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("parse-excel")]
    [Authorize(Policy = "Accounts.Create")]
    public async Task<IActionResult> ParseExcel(Microsoft.AspNetCore.Http.IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الرجاء اختيار ملف صالح.");

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest("يجب أن يكون الملف بصيغة إكسيل (.xlsx).");

        using var ms = new System.IO.MemoryStream();
        await file.CopyToAsync(ms);

        var command = new ParseAccountsExcelCommand
        {
            FileName = file.FileName,
            FileContent = ms.ToArray()
        };

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("import-bulk")]
    [Authorize(Policy = "Accounts.Create")]
    public async Task<IActionResult> ImportBulk([FromBody] System.Collections.Generic.List<ParsedAccountDto> accounts, [FromQuery] string? fileName = null)
    {
        if (accounts == null || !accounts.Any())
            return BadRequest("قائمة الحسابات فارغة.");

        var command = new ImportAccountsBulkCommand
        {
            Accounts = accounts,
            FileName = fileName ?? "AccountsImport.xlsx",
            ImportedBy = User.GetUsername() ?? "System"
        };
        var result = await _mediator.Send(command);
        
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpGet("download-template")]
    [Authorize(Policy = "Accounts.View")]
    public async Task<IActionResult> DownloadTemplate()
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("شجرة الحسابات");
        
        // Write headers
        worksheet.Cell(1, 1).Value = "رمز الحساب";
        worksheet.Cell(1, 2).Value = "اسم الحساب (عربي)";
        worksheet.Cell(1, 3).Value = "اسم الحساب (إنجليزي)";
        worksheet.Cell(1, 4).Value = "نوع الحساب";
        worksheet.Cell(1, 5).Value = "طبيعة الحساب";
        worksheet.Cell(1, 6).Value = "رمز الحساب الأب";
        worksheet.Cell(1, 7).Value = "تجميعي؟";
        worksheet.Cell(1, 8).Value = "الرصيد الافتتاحي";
        
        // Style headers
        var headerRange = worksheet.Range("A1:H1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
        
        // Add sample row 1
        worksheet.Cell(2, 1).Value = "1";
        worksheet.Cell(2, 2).Value = "الأصول";
        worksheet.Cell(2, 3).Value = "Assets";
        worksheet.Cell(2, 4).Value = "أصول";
        worksheet.Cell(2, 5).Value = "مدين";
        worksheet.Cell(2, 6).Value = "";
        worksheet.Cell(2, 7).Value = "نعم";
        worksheet.Cell(2, 8).Value = 0;
        
        // Add sample row 2
        worksheet.Cell(3, 1).Value = "101";
        worksheet.Cell(3, 2).Value = "الأصول المتداولة";
        worksheet.Cell(3, 3).Value = "Current Assets";
        worksheet.Cell(3, 4).Value = "أصول";
        worksheet.Cell(3, 5).Value = "مدين";
        worksheet.Cell(3, 6).Value = "1";
        worksheet.Cell(3, 7).Value = "نعم";
        worksheet.Cell(3, 8).Value = 0;

        // Add sample row 3
        worksheet.Cell(4, 1).Value = "10101";
        worksheet.Cell(4, 2).Value = "الصندوق الرئيسي";
        worksheet.Cell(4, 3).Value = "Main Safe";
        worksheet.Cell(4, 4).Value = "أصول";
        worksheet.Cell(4, 5).Value = "مدين";
        worksheet.Cell(4, 6).Value = "101";
        worksheet.Cell(4, 7).Value = "لا";
        worksheet.Cell(4, 8).Value = 15000;

        // Create Lookups sheet for Dropdown values
        var lookupSheet = workbook.Worksheets.Add("Lookups");
        
        // Types
        lookupSheet.Cell(1, 1).Value = "الأنواع";
        lookupSheet.Cell(2, 1).Value = "أصول";
        lookupSheet.Cell(3, 1).Value = "خصوم";
        lookupSheet.Cell(4, 1).Value = "حقوق ملكية";
        lookupSheet.Cell(5, 1).Value = "إيرادات";
        lookupSheet.Cell(6, 1).Value = "مصروفات";

        // Natures
        lookupSheet.Cell(1, 2).Value = "الطبيعة";
        lookupSheet.Cell(2, 2).Value = "مدين";
        lookupSheet.Cell(3, 2).Value = "دائن";

        // Yes/No
        lookupSheet.Cell(1, 3).Value = "نعم/لا";
        lookupSheet.Cell(2, 3).Value = "نعم";
        lookupSheet.Cell(3, 3).Value = "لا";

        // Get existing accounts to populate parent code dropdown (respecting RLS)
        var accQuery = new GetAccountsQuery();
        if (!User.IsSystemAdmin()) accQuery.UserId = User.GetUserIdString();
        var accounts = await _mediator.Send(accQuery);
        lookupSheet.Cell(1, 4).Value = "الحسابات الحالية";
        int index = 2;
        foreach (var acc in accounts)
        {
            lookupSheet.Cell(index++, 4).Value = acc.AccountCode;
        }

        // Hide lookupSheet
        lookupSheet.Visibility = ClosedXML.Excel.XLWorksheetVisibility.Hidden;
        
        // Apply validations to sheet 1
        for (int r = 2; r <= 200; r++)
        {
            worksheet.Cell(r, 4).CreateDataValidation().List("Lookups!$A$2:$A$6", true);
            worksheet.Cell(r, 5).CreateDataValidation().List("Lookups!$B$2:$B$3", true);
            worksheet.Cell(r, 7).CreateDataValidation().List("Lookups!$C$2:$C$3", true);
            if (index > 2)
            {
                worksheet.Cell(r, 6).CreateDataValidation().List($"Lookups!$D$2:$D${index - 1}", true);
            }
        }
        
        worksheet.Columns().AdjustToContents();
        
        using var stream = new System.IO.MemoryStream();
        workbook.SaveAs(stream);
        var content = stream.ToArray();
        
        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ChartOfAccountsTemplate.xlsx");
    }

    [HttpGet("export-excel")]
    [Authorize(Policy = "Accounts.View")]
    public async Task<IActionResult> ExportExcel()
    {
        var accQuery = new GetAccountsQuery();
        if (!User.IsSystemAdmin()) accQuery.UserId = User.GetUserIdString();
        var accounts = (await _mediator.Send(accQuery)).ToList();
        var byId = accounts.ToDictionary(a => a.Id);

        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("دليل الحسابات");
        worksheet.RightToLeft = true;

        worksheet.Cell(1, 1).Value = "رمز الحساب";
        worksheet.Cell(1, 2).Value = "اسم الحساب (عربي)";
        worksheet.Cell(1, 3).Value = "اسم الحساب (إنجليزي)";
        worksheet.Cell(1, 4).Value = "نوع الحساب";
        worksheet.Cell(1, 5).Value = "طبيعة الحساب";
        worksheet.Cell(1, 6).Value = "رمز الحساب الأب";
        worksheet.Cell(1, 7).Value = "تجميعي؟";
        worksheet.Cell(1, 8).Value = "الرصيد الافتتاحي";
        worksheet.Cell(1, 9).Value = "الحالة";

        var headerRange = worksheet.Range("A1:I1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#3f51b5");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        int row = 2;
        foreach (var acc in accounts)
        {
            worksheet.Cell(row, 1).Value = acc.AccountCode;
            worksheet.Cell(row, 2).Value = acc.AccountNameAr;
            worksheet.Cell(row, 3).Value = acc.AccountNameEn;
            worksheet.Cell(row, 4).Value = acc.AccountType switch
            {
                ERPSystem.Domain.Accounting.Enums.AccountType.Asset => "أصول",
                ERPSystem.Domain.Accounting.Enums.AccountType.Liability => "خصوم",
                ERPSystem.Domain.Accounting.Enums.AccountType.Equity => "حقوق ملكية",
                ERPSystem.Domain.Accounting.Enums.AccountType.Revenue => "إيرادات",
                ERPSystem.Domain.Accounting.Enums.AccountType.Expense => "مصروفات",
                _ => ""
            };
            worksheet.Cell(row, 5).Value = acc.AccountNature == ERPSystem.Domain.Accounting.Enums.AccountNature.Debit ? "مدين" : "دائن";
            worksheet.Cell(row, 6).Value = acc.ParentAccountId.HasValue && byId.TryGetValue(acc.ParentAccountId.Value, out var parent)
                ? parent.AccountCode
                : "";
            worksheet.Cell(row, 7).Value = acc.IsSummary ? "نعم" : "لا";
            worksheet.Cell(row, 8).Value = acc.OpeningBalance;
            worksheet.Cell(row, 8).Style.NumberFormat.Format = "#,##0.000";
            worksheet.Cell(row, 9).Value = acc.IsActive ? "نشط" : "موقوف";
            if (acc.IsSummary) worksheet.Range($"A{row}:I{row}").Style.Font.Bold = true;
            row++;
        }

        worksheet.Columns().AdjustToContents();
        using var stream = new System.IO.MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"ChartOfAccounts_{DateTime.Now:yyyyMMdd}.xlsx");
    }
}
