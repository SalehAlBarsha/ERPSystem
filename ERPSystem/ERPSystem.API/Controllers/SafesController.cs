using ERPSystem.Application.Accounting.Safes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SafesController : ControllerBase
{
    private readonly IMediator _mediator;
    public SafesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Safes.View")]
    public async Task<IActionResult> Get()
    {
        var query = new GetSafesQuery();
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام");
        if (!isAdmin)
        {
            query.UserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }return Ok(await _mediator.Send(query));
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Safes.Create")]
    public async Task<IActionResult> Create([FromBody] CreateSafeCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Safes.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSafeCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
