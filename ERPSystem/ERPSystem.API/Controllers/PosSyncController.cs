using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.Queries;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Common.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PosSyncController : ControllerBase
{
    private readonly IMediator _mediator;
    public PosSyncController(IMediator mediator) => _mediator = mediator;

    [HttpGet("catalog/{configId}")]
    [Authorize(Policy = "PosOrder.View")]
    public async Task<ActionResult<List<PosProductDto>>> GetCatalog(int configId, [FromQuery] int? warehouseId = null)
    {
        try
        {
            var result = await _mediator.Send(new GetPosProductsQuery { PosConfigId = configId, WarehouseId = warehouseId });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("customers")]
    [Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetCustomers()
    {
        var query = new GetCustomersQuery();
        if (!User.IsSystemAdmin())
        {
            query.UserId = User.GetUserIdString();
        }
        return Ok(await _mediator.Send(query));
    }

    [HttpPost("sync-orders")]
    [Authorize(Policy = "PosOrder.Create")]
    public async Task<ActionResult<List<PosOrderSyncResult>>> SyncOrders([FromBody] SyncOfflineOrdersCommand command)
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
}
