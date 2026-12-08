using ClosedXML.Excel;
using ERPSystem.Application.Accounting.AccountStatements;
using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Accounting.JournalEntries.Queries;
using ERPSystem.Application.Common.Extensions;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JournalEntriesController : ControllerBase
{
    private readonly IMediator _mediator;
    public JournalEntriesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.View")]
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.View")]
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.View")]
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.Create")]
    public async Task<IActionResult> Create([FromBody] CreateJournalEntryCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.Edit")]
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.Delete")]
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.Post")]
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.Unpost")]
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.Post")]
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
}

[ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "Reports.AccountStatement")]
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

    [HttpPost("{id}/reverse")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.Post")]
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
}
