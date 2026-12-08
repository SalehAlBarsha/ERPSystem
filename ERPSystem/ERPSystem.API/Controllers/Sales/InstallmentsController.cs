using ERPSystem.Application.Sales.Commands;
using ERPSystem.Application.Sales.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Sales;

[ApiController]
[Route("api/sales/installments")]
[Authorize]
public class InstallmentsController : ControllerBase
{
    private readonly IMediator _mediator;
    public InstallmentsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Installments.View")]
    public async Task<IActionResult> Get([FromQuery] GetInstallmentsQuery query)
    {
        return Ok(await _mediator.Send(query));
    }

    [HttpPost("collect")]
    [Authorize(Policy = "Installments.Collect")]
    public async Task<IActionResult> Collect([FromBody] CollectInstallmentCommand command)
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
}
