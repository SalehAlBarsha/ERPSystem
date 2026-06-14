using ERPSystem.Application.Sales.Commands;
using ERPSystem.Application.Sales.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Sales;

[ApiController]
[Route("api/sales/clearings")]
[Authorize]
public class ClearingsController : ControllerBase
{
    private readonly IMediator _mediator;
    public ClearingsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] GetClearingsQuery query)
    {
        return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Authorize(Policy = "Clearings.Create")]
    public async Task<IActionResult> Create([FromBody] CreateClearingCommand command)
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
