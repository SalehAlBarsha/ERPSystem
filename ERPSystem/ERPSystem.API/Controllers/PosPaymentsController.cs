using ERPSystem.Application.POS.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PosPaymentsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PosPaymentsController(IMediator mediator) => _mediator = mediator;

    [HttpPost]
    [Authorize(Policy = "PosOrder.Edit")]
    public async Task<ActionResult<bool>> ProcessPayment([FromBody] ProcessPaymentCommand command)
    {
        try
        {
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
