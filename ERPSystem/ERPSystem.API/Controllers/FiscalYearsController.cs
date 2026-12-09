using ClosedXML.Excel;
using ERPSystem.Application.Accounting.Accounts.Queries;
using ERPSystem.Application.Accounting.CostCenters;
using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Accounting.Vendors;
using ERPSystem.Application.Common.Extensions;
using Microsoft.AspNetCore.RateLimiting;
using ERPSystem.Application.Accounting.FiscalYears.Commands;
using ERPSystem.Application.Accounting.FiscalYears.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Settings.View")]
public class FiscalYearsController : ControllerBase
{
    private readonly IMediator _mediator;

    public FiscalYearsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetFiscalYears()
    {
        var years = await _mediator.Send(new GetFiscalYearsQuery());
        return Ok(years);
    }

    [HttpPost]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> CreateFiscalYear([FromBody] CreateFiscalYearCommand command)
    {
        try
        {
            var yearId = await _mediator.Send(command);
            return Ok(new { Id = yearId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("periods/{periodId}/close")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> ClosePeriod(int periodId)
    {
        try
        {
            await _mediator.Send(new CloseFiscalPeriodCommand { PeriodId = periodId });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("periods/{periodId}/reopen")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> ReopenPeriod(int periodId)
    {
        try
        {
            await _mediator.Send(new ReopenFiscalPeriodCommand { PeriodId = periodId });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/close")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> CloseYear(int id, [FromBody] CloseFiscalYearCommand? command = null)
    {
        try
        {
            command ??= new CloseFiscalYearCommand();
            command.FiscalYearId = id;
            var closingEntryId = await _mediator.Send(command);
            return Ok(new { Success = true, ClosingJournalEntryId = closingEntryId });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/reopen")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> ReopenYear(int id)
    {
        try
        {
            await _mediator.Send(new ReopenFiscalYearCommand { FiscalYearId = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("{id}/opening-balances")]
    public async Task<IActionResult> GetOpeningBalances(int id)
    {
        return Ok(await _mediator.Send(new GetFiscalYearOpeningBalancesQuery { FiscalYearId = id }));
    }

    [HttpPut("{id}/opening-balances")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> SaveOpeningBalances(int id, [FromBody] SaveFiscalYearOpeningBalancesCommand command)
    {
        try
        {
            command.FiscalYearId = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("opening-balances/parse-excel")]
    [Authorize(Policy = "Settings.Edit")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    public async Task<IActionResult> ParseOpeningBalancesExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الرجاء اختيار ملف صالح.");

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest("يجب أن يكون الملف بصيغة إكسيل (.xlsx).");

        try
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var items = await _mediator.Send(new ParseOpeningBalancesExcelCommand
            {
                FileName = file.FileName,
                FileContent = ms.ToArray()
            });
            return Ok(items);
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("opening-balances/download-template")]
    [Authorize(Policy = "Settings.View")]
    public async Task<IActionResult> DownloadOpeningBalancesTemplate()
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("الأرصدة الافتتاحية");
        ws.RightToLeft = true;

        var headers = new[] { "رمز الحساب", "مدين", "دائن", "رمز مركز التكلفة", "رمز العميل", "رمز المورد", "ملاحظات" };
        for (int i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        var hr = ws.Range("A1:G1");
        hr.Style.Font.Bold = true;
        hr.Style.Fill.BackgroundColor = XLColor.FromHtml("#4F81BD");
        hr.Style.Font.FontColor = XLColor.White;

        ws.Cell(2, 1).Value = "10101";
        ws.Cell(2, 2).Value = 50000;
        ws.Cell(2, 3).Value = 0;
        ws.Cell(2, 7).Value = "رصيد افتتاحي للصندوق";

        ws.Cell(3, 1).Value = "30101";
        ws.Cell(3, 2).Value = 0;
        ws.Cell(3, 3).Value = 50000;
        ws.Cell(3, 7).Value = "رأس المال الافتتاحي";

        var lookup = workbook.Worksheets.Add("Lookups");
        var accQuery = new GetAccountsQuery();
        if (!User.IsSystemAdmin()) accQuery.UserId = User.GetUserIdString();
        var accounts = await _mediator.Send(accQuery);
        lookup.Cell(1, 1).Value = "الحسابات";
        int aIdx = 2;
        foreach (var a in accounts.Where(x => !x.IsSummary && x.IsActive)) lookup.Cell(aIdx++, 1).Value = a.AccountCode;

        var costCenters = await _mediator.Send(new GetCostCentersQuery());
        var parentCcIds = costCenters.Where(c => c.ParentId.HasValue).Select(c => c.ParentId!.Value).ToHashSet();
        lookup.Cell(1, 2).Value = "مراكز التكلفة";
        int ccIdx = 2;
        foreach (var cc in costCenters.Where(x => x.IsActive && !parentCcIds.Contains(x.Id))) lookup.Cell(ccIdx++, 2).Value = cc.Code;

        var custQuery = new GetCustomersQuery();
        if (!User.IsSystemAdmin()) custQuery.UserId = User.GetUserIdString();
        var customers = await _mediator.Send(custQuery);
        lookup.Cell(1, 3).Value = "العملاء";
        int cIdx = 2;
        foreach (var c in customers.Where(x => x.IsActive)) lookup.Cell(cIdx++, 3).Value = c.Code;

        var vendQuery = new GetVendorsQuery();
        if (!User.IsSystemAdmin()) vendQuery.UserId = User.GetUserIdString();
        var vendors = await _mediator.Send(vendQuery);
        lookup.Cell(1, 4).Value = "الموردين";
        int vIdx = 2;
        foreach (var v in vendors.Where(x => x.IsActive)) lookup.Cell(vIdx++, 4).Value = v.Code;

        lookup.Visibility = XLWorksheetVisibility.Hidden;

        for (int r = 2; r <= 300; r++)
        {
            if (aIdx > 2) ws.Cell(r, 1).CreateDataValidation().List($"Lookups!$A$2:$A${aIdx - 1}", true);
            if (ccIdx > 2) ws.Cell(r, 4).CreateDataValidation().List($"Lookups!$B$2:$B${ccIdx - 1}", true);
            if (cIdx > 2) ws.Cell(r, 5).CreateDataValidation().List($"Lookups!$C$2:$C${cIdx - 1}", true);
            if (vIdx > 2) ws.Cell(r, 6).CreateDataValidation().List($"Lookups!$D$2:$D${vIdx - 1}", true);
        }

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "OpeningBalancesTemplate.xlsx");
    }
}
