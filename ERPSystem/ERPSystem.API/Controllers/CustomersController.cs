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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Customers.View")]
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
}
