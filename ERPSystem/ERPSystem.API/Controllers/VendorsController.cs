using ERPSystem.Application.Accounting.Vendors;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VendorsController : ControllerBase
{
    private readonly IMediator _mediator;
    public VendorsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Vendors.View")]
    public async Task<IActionResult> Get()
    {
        var query = new GetVendorsQuery();
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام") || User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value == "admin";
        if (!isAdmin)
        {
            query.UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        }return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Vendors.Create")]
    public async Task<IActionResult> Create([FromBody] CreateVendorCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
