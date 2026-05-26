using ERPSystem.Application.Accounting.Banks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BanksController : ControllerBase
{
    private readonly IMediator _mediator;
    public BanksController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Banks.View")]
    public async Task<IActionResult> Get()
    {
        var query = new GetBanksQuery();
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام");
        if (!isAdmin)
        {
            query.UserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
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
