using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Common.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CustomersController : ControllerBase
{
    private readonly IMediator _mediator;
    public CustomersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var query = new GetCustomersQuery();
        if (!User.IsSystemAdmin())
        {
            query.UserId = User.GetUserIdString();
        }return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.Create")]
    public async Task<IActionResult> Create([FromBody] CreateCustomerCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCustomerCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.Delete")]
    public async Task<IActionResult> Delete(int id, [FromQuery] bool permanent = false)
    {
        try
        {
            var cmd = new DeleteCustomerCommand { Id = id, Permanent = permanent };
            var success = await _mediator.Send(cmd);
            if (!success) return BadRequest(new { Error = "Cannot delete: account has related transactions or not found." });
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("{id}/statement")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetStatement(int id, [FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId)
    {
        var query = new GetCustomerStatementQuery
        {
            CustomerId = id,
            FromDate = fromDate,
            ToDate = toDate,
            CostCenterId = costCenterId,
            CurrentUserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        try { return Ok(await _mediator.Send(query)); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet("balances")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetBalances([FromQuery] int? categoryId, [FromQuery] int? costCenterId, [FromQuery] bool onlyWithBalance = false)
    {
        var query = new GetCustomerBalancesQuery
        {
            CategoryId = categoryId,
            CostCenterId = costCenterId,
            OnlyWithBalance = onlyWithBalance,
            UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("trial-balance")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetTrialBalance([FromQuery] DateTime fromDate, [FromQuery] DateTime toDate, [FromQuery] int? costCenterId, [FromQuery] int? categoryId)
    {
        var query = new GetCustomerTrialBalanceQuery
        {
            FromDate = fromDate,
            ToDate = toDate,
            CostCenterId = costCenterId,
            CategoryId = categoryId,
            UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("aging")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.View")]
    public async Task<IActionResult> GetAging([FromQuery] DateTime asOfDate, [FromQuery] AgingMode mode, [FromQuery] int? categoryId)
    {
        var query = new GetCustomerAgingQuery
        {
            AsOfDate = asOfDate,
            Mode = mode,
            CategoryId = categoryId,
            UserId = User.IsSystemAdmin() ? null : User.GetUserIdString()
        };
        return Ok(await _mediator.Send(query));
    }
}
