using ERPSystem.Application.Accounting.Customers;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CustomersController : ControllerBase
{
    private readonly IMediator _mediator;
    public CustomersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> Get()
    {
        var query = new GetCustomersQuery();
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام") || User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value == "admin";
        if (!isAdmin)
        {
            query.UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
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
}
