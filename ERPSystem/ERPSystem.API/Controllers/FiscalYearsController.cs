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
}
