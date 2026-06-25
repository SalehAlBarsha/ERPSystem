using ERPSystem.Application.Accounting.AccountStatements;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Accounting.JournalEntries.Queries;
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
            IsDistributed = isDistributed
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
            SortDirection = sortDirection
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "JournalEntries.View")]
    public async Task<IActionResult> GetById(int id)
    {
        var entry = await _mediator.Send(new GetJournalEntryByIdQuery { Id = id });
        if (entry == null) return NotFound(new { Error = "القيد غير موجود" });
        return Ok(entry);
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
}

[ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "Reports.AccountStatement")]
public class AccountStatementController : ControllerBase
{
    private readonly IMediator _mediator;
    public AccountStatementController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int accountId, [FromQuery] DateTime fromDate, [FromQuery] DateTime toDate)
    {
        try
        {
            var query = new GetAccountStatementQuery
            {
                AccountId = accountId,
                FromDate = fromDate,
                ToDate = toDate
            };

            bool isAdmin = User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام");
            if (!isAdmin)
            {
                query.CurrentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            }

            var result = await _mediator.Send(query);
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
