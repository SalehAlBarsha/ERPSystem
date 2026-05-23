using ERPSystem.Application.Accounting.FiscalYears.Commands;
using ERPSystem.Application.Accounting.FiscalYears.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "Settings.View")]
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
}
