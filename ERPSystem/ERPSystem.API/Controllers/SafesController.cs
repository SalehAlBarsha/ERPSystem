using ERPSystem.Application.Accounting.Safes;
using ERPSystem.Application.Common.Extensions;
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
    public async Task<IActionResult> Get()
    {
        var query = new GetSafesQuery();
        if (!User.IsSystemAdmin())
        {
            query.UserId = User.GetUserIdString();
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

    [HttpDelete("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Safes.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await _mediator.Send(new DeleteSafeCommand { Id = id }); return Ok(new { Success = true }); }
        catch (KeyNotFoundException ex) { return NotFound(new { Error = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
