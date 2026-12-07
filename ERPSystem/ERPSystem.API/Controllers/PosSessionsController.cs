using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.Queries;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PosSessionsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PosSessionsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "PosSession.View")]
    public async Task<ActionResult<List<PosSessionDto>>> GetAll([FromQuery] int? posConfigId, [FromQuery] PosSessionStatus? status)
    {
        int? userId = User.IsSystemAdmin() ? null : User.GetUserId();
        var result = await _mediator.Send(new GetPosSessionsQuery 
        { 
            PosConfigId = posConfigId, 
            Status = status,
            UserId = userId
        });
        return Ok(result);
    }

    [HttpGet("active/{configId}")]
    [Authorize(Policy = "PosSession.View")]
    public async Task<ActionResult<PosSessionDto>> GetActiveSession(int configId)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null) return Unauthorized();

        var result = await _mediator.Send(new GetActiveSessionQuery 
        { 
            PosConfigId = configId, 
            UserId = int.Parse(userIdClaim.Value) 
        });

        if (result == null) return NotFound(new { Message = "No active session found." });
        return Ok(result);
    }

    [HttpGet("{id}/summary")]
    [Authorize(Policy = "PosSession.View")]
    public async Task<ActionResult<PosSessionSummaryDto>> GetSummary(int id)
    {
        try
        {
            var result = await _mediator.Send(new GetSessionSummaryQuery { SessionId = id });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("open")]
    [Authorize(Policy = "PosSession.Open")]
    public async Task<ActionResult<int>> Open([FromBody] OpenSessionCommand command)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null) return Unauthorized();

        try
        {
            command.OpenedByUserId = int.Parse(userIdClaim.Value);
            var id = await _mediator.Send(command);
            return Ok(new { SessionId = id });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/soft-close")]
    [Authorize(Policy = "PosSession.Close")]
    public async Task<ActionResult<bool>> SoftClose(int id, [FromBody] SoftCloseSessionCommand command)
    {
        if (id != command.SessionId) return BadRequest(new { Error = "Id mismatch" });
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

    [HttpPost("{id}/hard-close")]
    [Authorize(Policy = "PosSession.HardClose")]
    public async Task<ActionResult<bool>> HardClose(int id)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null) return Unauthorized();

        try
        {
            var command = new HardCloseSessionCommand
            {
                SessionId = id,
                ClosedByUserId = int.Parse(userIdClaim.Value)
            };
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            var innerMsg = ex.InnerException != null ? $"\nالتفاصيل: {ex.InnerException.Message}" : "";
            return BadRequest(new { Error = $"{ex.Message}{innerMsg}" });
        }
    }

    [HttpPost("{id}/reopen")]
    [Authorize(Policy = "PosSession.Close")]
    public async Task<ActionResult<bool>> Reopen(int id)
    {
        try
        {
            var result = await _mediator.Send(new ReopenSessionCommand { SessionId = id });
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/revert-hard-close")]
    [Authorize(Policy = "PosSession.HardClose")]
    public async Task<ActionResult<bool>> RevertHardClose(int id)
    {
        try
        {
            var result = await _mediator.Send(new RevertHardCloseSessionCommand { SessionId = id });
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("{id}/cash-movements")]
    [Authorize(Policy = "PosOrder.Create")]
    public async Task<ActionResult<List<PosCashMovementDto>>> GetCashMovements(int id)
    {
        return Ok(await _mediator.Send(new GetSessionCashMovementsQuery { SessionId = id }));
    }

    [HttpPost("verify-supervisor-pin")]
    [Authorize(Policy = "PosOrder.Create")]
    public async Task<ActionResult<VerifySupervisorPinResult>> VerifySupervisorPin([FromBody] VerifySupervisorPinCommand command)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int uid))
            command.CurrentUserId = uid;

        var result = await _mediator.Send(command);
        return Ok(result);
    }
}
