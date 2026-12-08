using ERPSystem.Application.Accounting.Budgets;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BudgetsController : ControllerBase
{
    private readonly IMediator _mediator;
    public BudgetsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetAll([FromQuery] int? fiscalYearId = null)
        => Ok(await _mediator.Send(new GetBudgetsQuery { FiscalYearId = fiscalYearId }));

    [HttpPost]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> Create([FromBody] CreateBudgetCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/approve")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> Approve(int id)
    {
        try { return Ok(new { Success = await _mediator.Send(new ApproveBudgetCommand { Id = id }) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("{id}/variance")]
    [Authorize(Policy = "Reports.FinancialStatements")]
    public async Task<IActionResult> GetVariance(int id)
    {
        try { return Ok(await _mediator.Send(new GetBudgetVarianceQuery { BudgetId = id })); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
