using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.Sales.Commands;
using ERPSystem.Application.Sales.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Sales;

[ApiController]
[Route("api/sales/trade-ins")]
[Authorize]
public class TradeInsController : ControllerBase
{
    private readonly IMediator _mediator;
    public TradeInsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] GetTradeInsQuery query)
    {
        query.UserId = User.IsSystemAdmin() ? null : User.GetUserId();
        return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Authorize(Policy = "TradeIn.Create")]
    public async Task<IActionResult> Create([FromBody] CreateTradeInCommand command)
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
}
