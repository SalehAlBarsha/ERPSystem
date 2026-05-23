using ERPSystem.Application.Accounting.Banks;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BanksController : ControllerBase
{
    private readonly IMediator _mediator;
    public BanksController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Banks.View")]
    public async Task<IActionResult> Get()
    {
        var query = new GetBanksQuery();
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام") || User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value == "admin";
        if (!isAdmin)
        {
            query.UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        }return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Banks.Create")]
    public async Task<IActionResult> Create([FromBody] CreateBankCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Banks.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateBankCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
