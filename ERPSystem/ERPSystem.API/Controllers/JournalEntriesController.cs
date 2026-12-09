using ERPSystem.API.BackgroundServices;
using Microsoft.AspNetCore.RateLimiting;
using ClosedXML.Excel;
using ERPSystem.Application.Accounting.Accounts.Queries;
using ERPSystem.Application.Accounting.AccountStatements;
using ERPSystem.Application.Accounting.CostCenters;
using ERPSystem.Application.Accounting.Currencies;
using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Accounting.JournalEntries.Queries;
using ERPSystem.Application.Accounting.Vendors;
using ERPSystem.Application.Common.Extensions;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JournalEntriesController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly JournalImportJobQueue _importJobQueue;

    public JournalEntriesController(IMediator mediator, JournalImportJobQueue importJobQueue)
    {
        _mediator = mediator;
        _importJobQueue = importJobQueue;
    }

    [HttpGet]
    [Authorize(Policy = "JournalEntries.View")]
    public async Task<IActionResult> GetJournalEntries(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate,
        [FromQuery] int? status, [FromQuery] bool? isDistributed)
    {
        var query = new GetJournalEntriesQuery
        {
            FromDate = fromDate, ToDate = toDate,
            Status = status.HasValue ? (JournalEntryStatus)status.Value : null,
            IsDistributed = isDistributed,
            CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("paged")]
    [Authorize(Policy = "JournalEntries.View")]
    public async Task<IActionResult> GetJournalEntriesPaged(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate,
        [FromQuery] int? status, [FromQuery] bool? isDistributed, [FromQuery] string? search,
        [FromQuery] int pageNumber = 0, [FromQuery] int pageSize = 10,
        [FromQuery] string? sortLabel = null, [FromQuery] string? sortDirection = null)
    {
        var query = new GetJournalEntriesPagedQuery
        {
            FromDate = fromDate, ToDate = toDate,
            Status = status.HasValue ? (JournalEntryStatus)status.Value : null,
            IsDistributed = isDistributed,
            Search = search,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SortLabel = sortLabel,
            SortDirection = sortDirection,
            CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "JournalEntries.View")]
    public async Task<IActionResult> GetById(int id)
    {
        try
        {
            var entry = await _mediator.Send(new GetJournalEntryByIdQuery
            {
                Id = id,
                CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });
            if (entry == null) return NotFound(new { Error = "القيد غير موجود" });
            return Ok(entry);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost]
    [Authorize(Policy = "JournalEntries.Create")]
    public async Task<IActionResult> Create([FromBody] CreateJournalEntryCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "JournalEntries.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateJournalEntryCommand command)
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
    [Authorize(Policy = "JournalEntries.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeleteJournalEntryCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/post")]
    [Authorize(Policy = "JournalEntries.Post")]
    public async Task<IActionResult> Post(int id)
    {
        try
        {
            await _mediator.Send(new PostJournalEntryCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/unpost")]
    [Authorize(Policy = "JournalEntries.Unpost")]
    public async Task<IActionResult> Unpost(int id)
    {
        try
        {
            await _mediator.Send(new UnpostJournalEntryCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/reverse")]
    [Authorize(Policy = "JournalEntries.Post")]
    public async Task<IActionResult> Reverse(int id, [FromBody] ReverseJournalEntryCommand? command = null)
    {
        try
        {
            command ??= new ReverseJournalEntryCommand();
            command.Id = id;
            var reversalId = await _mediator.Send(command);
            return Ok(new { ReversalId = reversalId });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("parse-excel")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    [Authorize(Policy = "JournalEntries.Create")]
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

            var command = new ParseJournalEntriesExcelCommand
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
    [Authorize(Policy = "JournalEntries.Create")]
    public async Task<IActionResult> ImportBulk([FromBody] List<ParsedJournalEntryLineDto> lines, [FromQuery] string? fileName = null)
    {
        if (lines == null || !lines.Any())
            return BadRequest("قائمة سطور القيود فارغة.");

        var command = new ImportJournalEntriesBulkCommand
        {
            Lines = lines,
            FileName = fileName ?? "JournalEntriesImport.xlsx",
            ImportedBy = User.GetUsername() ?? "System"
        };

        var result = await _mediator.Send(command);
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    /// <summary>
    /// High-throughput background Excel import for huge files (500,000+ rows).
    /// Streams the uploaded .xlsx directly to a temp file, enqueues it in the background
    /// processor (OpenXmlReader + SqlBulkCopy), and returns a jobId immediately to avoid
    /// HTTP timeouts or browser/SignalR disconnections.
    /// </summary>
    [HttpPost("import-excel-job")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    [Authorize(Policy = "JournalEntries.Create")]
    [RequestSizeLimit(262_144_000)] // 250 MB
    [RequestFormLimits(MultipartBodyLengthLimit = 262_144_000)]
    public async Task<IActionResult> StartImportExcelJob(IFormFile file, [FromQuery] bool skipInvalidEntries = false, [FromQuery] bool autoPost = false)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { Error = "الرجاء اختيار ملف صالح." });

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { Error = "يجب أن يكون الملف بصيغة إكسيل (.xlsx)." });

        var tempDir = Path.Combine(Path.GetTempPath(), "ERPSystem_JournalImports");
        Directory.CreateDirectory(tempDir);
        var tempPath = Path.Combine(tempDir, $"{Guid.NewGuid():N}.xlsx");

        try
        {
            await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await file.CopyToAsync(fs);
            }

            var importedBy = User.GetUsername() ?? "System";
            var jobId = _importJobQueue.Enqueue(tempPath, file.FileName, importedBy, skipInvalidEntries, autoPost);

            return Accepted(new JournalImportJobStartResponse
            {
                JobId = jobId,
                FileName = file.FileName,
                Message = "تم رفع الملف وبدء المعالجة السريعة في الخلفية."
            });
        }
        catch (Exception ex)
        {
            try { if (System.IO.File.Exists(tempPath)) System.IO.File.Delete(tempPath); } catch { }
            return BadRequest(new { Error = $"فشل استلام الملف: {ex.Message}" });
        }
    }

    [HttpGet("import-jobs/{jobId}")]
    [Authorize(Policy = "JournalEntries.Create")]
    public IActionResult GetImportJobStatus(string jobId)
    {
        var status = _importJobQueue.GetStatus(jobId);
        if (status == null)
            return NotFound(new { Error = "مهمة الاستيراد غير موجودة أو انتهت صلاحيتها." });

        return Ok(status);
    }

    [HttpGet("download-template")]
    [Authorize(Policy = "JournalEntries.View")]
    public async Task<IActionResult> DownloadTemplate()
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("القيود اليومية");
        worksheet.RightToLeft = true;

        var headers = new[]
        {
            "رقم المجموعة / القيد",
            "تاريخ القيد",
            "البيان العام",
            "المرجع",
            "رمز العملة",
            "سعر الصرف",
            "رمز الحساب",
            "مدين",
            "دائن",
            "بيان السطر",
            "رمز مركز التكلفة",
            "رمز العميل",
            "رمز المورد"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            worksheet.Cell(1, i + 1).Value = headers[i];
        }

        var headerRange = worksheet.Range("A1:M1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = XLColor.White;

        var todayStr = DateTime.Today.ToString("yyyy-MM-dd");

        // Sample balanced journal entry (Group 1)
        worksheet.Cell(2, 1).Value = "1";
        worksheet.Cell(2, 2).Value = todayStr;
        worksheet.Cell(2, 3).Value = "قيد مصروف إيجار شهري";
        worksheet.Cell(2, 4).Value = "REF-001";
        worksheet.Cell(2, 5).Value = "";
        worksheet.Cell(2, 6).Value = "";
        worksheet.Cell(2, 7).Value = "50101";
        worksheet.Cell(2, 8).Value = 2500;
        worksheet.Cell(2, 9).Value = 0;
        worksheet.Cell(2, 10).Value = "مصروف إيجار المكتب";
        worksheet.Cell(2, 11).Value = "";
        worksheet.Cell(2, 12).Value = "";
        worksheet.Cell(2, 13).Value = "";

        worksheet.Cell(3, 1).Value = "1";
        worksheet.Cell(3, 2).Value = todayStr;
        worksheet.Cell(3, 3).Value = "قيد مصروف إيجار شهري";
        worksheet.Cell(3, 4).Value = "REF-001";
        worksheet.Cell(3, 5).Value = "";
        worksheet.Cell(3, 6).Value = "";
        worksheet.Cell(3, 7).Value = "10101";
        worksheet.Cell(3, 8).Value = 0;
        worksheet.Cell(3, 9).Value = 2500;
        worksheet.Cell(3, 10).Value = "سداد من الصندوق الرئيسي";
        worksheet.Cell(3, 11).Value = "";
        worksheet.Cell(3, 12).Value = "";
        worksheet.Cell(3, 13).Value = "";

        // Lookups sheet for dropdowns
        var lookupSheet = workbook.Worksheets.Add("Lookups");

        var currencies = await _mediator.Send(new GetCurrenciesQuery());
        lookupSheet.Cell(1, 1).Value = "العملات";
        int currIdx = 2;
        foreach (var curr in currencies.Where(c => c.IsActive))
            lookupSheet.Cell(currIdx++, 1).Value = curr.Code;

        var accQuery = new GetAccountsQuery();
        if (!User.IsSystemAdmin()) accQuery.UserId = User.GetUserIdString();
        var accounts = await _mediator.Send(accQuery);
        lookupSheet.Cell(1, 2).Value = "الحسابات الفرعية";
        int accIdx = 2;
        foreach (var acc in accounts.Where(a => !a.IsSummary && a.IsActive))
            lookupSheet.Cell(accIdx++, 2).Value = acc.AccountCode;

        var costCenters = await _mediator.Send(new GetCostCentersQuery());
        var parentCcIds = costCenters.Where(c => c.ParentId.HasValue).Select(c => c.ParentId!.Value).ToHashSet();
        lookupSheet.Cell(1, 3).Value = "مراكز التكلفة";
        int ccIdx = 2;
        foreach (var cc in costCenters.Where(c => c.IsActive && !parentCcIds.Contains(c.Id)))
            lookupSheet.Cell(ccIdx++, 3).Value = cc.Code;

        var custQuery = new GetCustomersQuery();
        if (!User.IsSystemAdmin()) custQuery.UserId = User.GetUserIdString();
        var customers = await _mediator.Send(custQuery);
        lookupSheet.Cell(1, 4).Value = "العملاء";
        int custIdx = 2;
        foreach (var c in customers.Where(x => x.IsActive))
            lookupSheet.Cell(custIdx++, 4).Value = c.Code;

        var vendQuery = new GetVendorsQuery();
        if (!User.IsSystemAdmin()) vendQuery.UserId = User.GetUserIdString();
        var vendors = await _mediator.Send(vendQuery);
        lookupSheet.Cell(1, 5).Value = "الموردين";
        int vendIdx = 2;
        foreach (var v in vendors.Where(x => x.IsActive))
            lookupSheet.Cell(vendIdx++, 5).Value = v.Code;

        lookupSheet.Visibility = XLWorksheetVisibility.Hidden;

        for (int r = 2; r <= 300; r++)
        {
            if (currIdx > 2)
                worksheet.Cell(r, 5).CreateDataValidation().List($"Lookups!$A$2:$A${currIdx - 1}", true);
            if (accIdx > 2)
                worksheet.Cell(r, 7).CreateDataValidation().List($"Lookups!$B$2:$B${accIdx - 1}", true);
            if (ccIdx > 2)
                worksheet.Cell(r, 11).CreateDataValidation().List($"Lookups!$C$2:$C${ccIdx - 1}", true);
            if (custIdx > 2)
                worksheet.Cell(r, 12).CreateDataValidation().List($"Lookups!$D$2:$D${custIdx - 1}", true);
            if (vendIdx > 2)
                worksheet.Cell(r, 13).CreateDataValidation().List($"Lookups!$E$2:$E${vendIdx - 1}", true);
        }

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "JournalEntriesTemplate.xlsx");
    }

    [HttpPost("bulk-post")]
    [Authorize(Policy = "JournalEntries.Post")]
    public async Task<IActionResult> BulkPost([FromBody] BulkPostJournalEntriesCommand command)
    {
        if (command == null || (!command.PostAllMatchingDrafts && (command.EntryIds == null || !command.EntryIds.Any())))
            return BadRequest(new { Error = "يرجى تحديد قيد واحد على الأقل للترحيل." });

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("export-excel")]
    [Authorize(Policy = "JournalEntries.View")]
    [EnableRateLimiting("HeavyExportImportPolicy")]
    public async Task<IActionResult> ExportExcel([FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] int? status)
    {
        var query = new GetJournalEntriesQuery
        {
            FromDate = fromDate,
            ToDate = toDate,
            Status = status.HasValue ? (JournalEntryStatus)status.Value : null,
            CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        var entries = await _mediator.Send(query);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("القيود اليومية");
        ws.RightToLeft = true;

        var headers = new[] { "رقم القيد", "التاريخ", "البيان", "المرجع", "إجمالي المدين", "إجمالي الدائن", "الحالة" };
        for (int i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        var hr = ws.Range("A1:G1");
        hr.Style.Font.Bold = true;
        hr.Style.Fill.BackgroundColor = XLColor.FromHtml("#3f51b5");
        hr.Style.Font.FontColor = XLColor.White;

        int row = 2;
        foreach (var e in entries)
        {
            ws.Cell(row, 1).Value = e.EntryNumber;
            ws.Cell(row, 2).Value = e.EntryDate.ToString("yyyy/MM/dd");
            ws.Cell(row, 3).Value = e.Description;
            ws.Cell(row, 4).Value = e.Reference ?? "";
            ws.Cell(row, 5).Value = e.TotalDebit;
            ws.Cell(row, 6).Value = e.TotalCredit;
            ws.Cell(row, 7).Value = e.Status switch
            {
                JournalEntryStatus.Draft => "مسودة",
                JournalEntryStatus.Posted => "مرحّل",
                JournalEntryStatus.Voided => "ملغي",
                _ => ""
            };
            row++;
        }

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"JournalEntries_{DateTime.Now:yyyyMMdd}.xlsx");
    }
}

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Reports.AccountStatement")]
public class AccountStatementController : ControllerBase
{
    private readonly IMediator _mediator;
    public AccountStatementController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] int accountId,
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? costCenterId = null,
        [FromQuery] int? customerId = null,
        [FromQuery] int? vendorId = null)
    {
        try
        {
            var query = new GetAccountStatementQuery
            {
                AccountId = accountId,
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                CustomerId = customerId,
                VendorId = vendorId,
                CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            };

            var result = await _mediator.Send(query);
            return Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("excel")]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] int accountId,
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? costCenterId = null,
        [FromQuery] int? customerId = null,
        [FromQuery] int? vendorId = null)
    {
        try
        {
            var data = await _mediator.Send(new GetAccountStatementQuery
            {
                AccountId = accountId,
                FromDate = fromDate,
                ToDate = toDate,
                CostCenterId = costCenterId,
                CustomerId = customerId,
                VendorId = vendorId,
                CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
            });

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("كشف الحساب");
            ws.RightToLeft = true;

            ws.Cell(1, 1).Value = $"كشف حساب: {data.AccountCode} - {data.AccountNameAr}";
            ws.Range(1, 1, 1, 8).Merge().Style.Font.Bold = true;
            ws.Cell(2, 1).Value = $"الفترة من {fromDate:yyyy/MM/dd} إلى {toDate:yyyy/MM/dd}";
            ws.Cell(3, 1).Value = $"الرصيد الافتتاحي: {data.OpeningBalance:N2}";
            ws.Cell(3, 4).Value = $"إجمالي مدين: {data.TotalDebit:N2}";
            ws.Cell(3, 6).Value = $"إجمالي دائن: {data.TotalCredit:N2}";
            ws.Cell(3, 8).Value = $"الرصيد الختامي: {data.ClosingBalance:N2}";

            var headers = new[] { "التاريخ", "رقم القيد", "المصدر", "البيان", "مركز التكلفة", "مدين", "دائن", "الرصيد" };
            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(5, c + 1).Value = headers[c];
                ws.Cell(5, c + 1).Style.Font.Bold = true;
                ws.Cell(5, c + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            }

            int r = 6;
            foreach (var line in data.Lines)
            {
                ws.Cell(r, 1).Value = line.Date.ToString("yyyy/MM/dd");
                ws.Cell(r, 2).Value = line.EntryNumber;
                ws.Cell(r, 3).Value = line.Source;
                ws.Cell(r, 4).Value = line.Description;
                ws.Cell(r, 5).Value = line.CostCenterName ?? "-";
                ws.Cell(r, 6).Value = line.Debit;
                ws.Cell(r, 7).Value = line.Credit;
                ws.Cell(r, 8).Value = line.RunningBalance;
                r++;
            }

            ws.Columns().AdjustToContents();
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"AccountStatement_{data.AccountCode}_{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}.xlsx");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

}
