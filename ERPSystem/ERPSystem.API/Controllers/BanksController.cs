using ERPSystem.Application.Accounting.Banks;
using ERPSystem.Application.Common.Extensions;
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
    public async Task<IActionResult> Get()
    {
        var query = new GetBanksQuery();
        if (!User.IsSystemAdmin())
        {
            query.UserId = User.GetUserIdString();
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

    [HttpDelete("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Banks.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await _mediator.Send(new DeleteBankCommand { Id = id }); return Ok(new { Success = true }); }
        catch (KeyNotFoundException ex) { return NotFound(new { Error = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
