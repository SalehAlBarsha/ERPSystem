using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PosCashController : ControllerBase
{
    private readonly IMediator _mediator;
    public PosCashController(IMediator mediator) => _mediator = mediator;

    [HttpPost("movement")]
    [Authorize(Policy = "PosCash.Move")]
    public async Task<ActionResult<PosCashMovementDto>> RecordCashMovement([FromBody] RecordCashMovementCommand command)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null) return Unauthorized();

        try
        {
            command.PerformedByUserId = int.Parse(userIdClaim.Value);
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("drop")]
    [Authorize(Policy = "PosCash.Drop")]
    public async Task<ActionResult<PosCashMovementDto>> RecordCashDrop([FromBody] RecordCashDropCommand command)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null) return Unauthorized();

        try
        {
            command.PerformedByUserId = int.Parse(userIdClaim.Value);
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("collect-debt")]
    [Authorize(Policy = "PosCash.Collect")]
    public async Task<ActionResult<bool>> CollectDebt([FromBody] CollectDebtCommand command)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null) return Unauthorized();

        try
        {
            command.PerformedByUserId = int.Parse(userIdClaim.Value);
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
