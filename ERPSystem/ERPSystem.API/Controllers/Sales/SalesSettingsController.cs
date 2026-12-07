using ERPSystem.Application.Sales.Commands;
using ERPSystem.Application.Sales.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Sales;

[ApiController]
[Route("api/sales/settings")]
[Authorize]
public class SalesSettingsController : ControllerBase
{
    private readonly IMediator _mediator;
    public SalesSettingsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        return Ok(await _mediator.Send(new GetSalesSettingsQuery()));
    }

    [HttpPut]
    [Authorize(Policy = "SalesSettings.Edit")]
    public async Task<IActionResult> Update([FromBody] UpdateSalesSettingsCommand command)
    {
        try
        {
            var success = await _mediator.Send(command);
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("posting-rules")]
    [Authorize(Policy = "SalesSettings.View")]
    public async Task<IActionResult> GetRules()
    {
        return Ok(await _mediator.Send(new GetSalesPostingRulesQuery()));
    }

    [HttpPost("posting-rules")]
    [Authorize(Policy = "SalesSettings.Edit")]
    public async Task<IActionResult> CreateRule([FromBody] CreateSalesPostingRuleCommand command)
    {
        try
        {
            var id = await _mediator.Send(command);
            return Ok(new { Id = id });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("posting-rules/{id}")]
    [Authorize(Policy = "SalesSettings.Edit")]
    public async Task<IActionResult> UpdateRule(int id, [FromBody] UpdateSalesPostingRuleCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpDelete("posting-rules/{id}")]
    [Authorize(Policy = "SalesSettings.Edit")]
    public async Task<IActionResult> DeleteRule(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteSalesPostingRuleCommand { Id = id });
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
