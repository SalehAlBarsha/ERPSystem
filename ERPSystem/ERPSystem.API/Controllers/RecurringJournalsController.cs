using ERPSystem.Application.Accounting.JournalEntries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RecurringJournalsController : ControllerBase
{
    private readonly IMediator _mediator;
    public RecurringJournalsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "JournalEntries.View")]
    public async Task<IActionResult> GetAll() => Ok(await _mediator.Send(new GetRecurringJournalTemplatesQuery()));

    [HttpPost]
    [Authorize(Policy = "JournalEntries.Create")]
    public async Task<IActionResult> Create([FromBody] CreateRecurringJournalTemplateCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("run")]
    [Authorize(Policy = "JournalEntries.Create")]
    public async Task<IActionResult> Run([FromBody] RunRecurringJournalsCommand? command = null)
    {
        try { return Ok(await _mediator.Send(command ?? new RunRecurringJournalsCommand())); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/toggle")]
    [Authorize(Policy = "JournalEntries.Edit")]
    public async Task<IActionResult> Toggle(int id)
    {
        try { return Ok(new { Success = await _mediator.Send(new ToggleRecurringTemplateCommand { Id = id }) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
