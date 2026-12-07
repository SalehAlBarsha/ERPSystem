using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.Queries;
using ERPSystem.Application.POS.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PosOrdersController : ControllerBase
{
    private readonly IMediator _mediator;
    public PosOrdersController(IMediator mediator) => _mediator = mediator;

    [HttpGet("dashboard")]
    [Authorize(Policy = "PosSession.View")]
    public async Task<ActionResult<PosDashboardDto>> GetDashboard([FromQuery] DateTime? date)
    {
        return Ok(await _mediator.Send(new GetPosDashboardQuery { Date = date }));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "PosOrder.View")]
    public async Task<ActionResult<PosOrderDto>> GetById(int id)
    {
        var result = await _mediator.Send(new GetOrderDetailsQuery { Id = id });
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("number/{orderNumber}")]
    [Authorize(Policy = "PosOrder.View")]
    public async Task<ActionResult<PosOrderDto>> GetByOrderNumber(string orderNumber)
    {
        var result = await _mediator.Send(new GetOrderDetailsQuery { OrderNumber = orderNumber });
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("session/{sessionId}")]
    [Authorize(Policy = "PosOrder.View")]
    public async Task<ActionResult<List<PosOrderDto>>> GetSessionOrders(int sessionId)
    {
        return Ok(await _mediator.Send(new GetSessionOrdersQuery { SessionId = sessionId }));
    }

    [HttpGet("search")]
    [Authorize(Policy = "PosOrder.View")]
    public async Task<ActionResult<List<PosOrderDto>>> Search([FromQuery] SearchOrdersQuery query)
    {
        query.UserId = User.IsSystemAdmin() ? null : User.GetUserId();
        return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Authorize(Policy = "PosOrder.Create")]
    public async Task<ActionResult<PosOrderDto>> Create([FromBody] CreateOrderCommand command)
    {
        try
        {
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("refund")]
    [Authorize(Policy = "PosOrder.Refund")]
    public async Task<ActionResult<PosOrderDto>> CreateRefund([FromBody] CreateRefundOrderCommand command)
    {
        try
        {
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/cancel")]
    [Authorize(Policy = "PosOrder.Cancel")]
    public async Task<ActionResult<bool>> Cancel(int id, [FromBody] CancelPosOrderCommand? command)
    {
        try
        {
            var cmd = command ?? new CancelPosOrderCommand();
            cmd.OrderId = id;
            var result = await _mediator.Send(cmd);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
