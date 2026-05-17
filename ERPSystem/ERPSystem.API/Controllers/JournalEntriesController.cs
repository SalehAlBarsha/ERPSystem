using ERPSystem.Application.Accounting.JournalEntries.Commands;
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

    public JournalEntriesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetJournalEntries(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int? status,
        [FromQuery] bool? isDistributed)
    {
        var query = new GetJournalEntriesQuery
        {
            FromDate = fromDate,
            ToDate = toDate,
            Status = status.HasValue ? (JournalEntryStatus)status.Value : null,
            IsDistributed = isDistributed
        };
        var entries = await _mediator.Send(query);
        return Ok(entries);
    }

    [HttpPost]
    public async Task<IActionResult> CreateJournalEntry([FromBody] CreateJournalEntryCommand command)
    {
        try
        {
            var entryId = await _mediator.Send(command);
            return Ok(new { Id = entryId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/post")]
    public async Task<IActionResult> PostJournalEntry(int id)
    {
        try
        {
            await _mediator.Send(new PostJournalEntryCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
