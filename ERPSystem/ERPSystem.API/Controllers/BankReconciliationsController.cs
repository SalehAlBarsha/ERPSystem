using ERPSystem.Application.Accounting.Banks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BankReconciliationsController : ControllerBase
{
    private readonly IMediator _mediator;
    public BankReconciliationsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Banks.View")]
    public async Task<IActionResult> GetAll([FromQuery] int? bankId = null)
    {
        var isAdmin = ERPSystem.Application.Common.Extensions.ClaimsPrincipalExtensions.IsSystemAdmin(User);
        var userId = isAdmin ? null : ERPSystem.Application.Common.Extensions.ClaimsPrincipalExtensions.GetUserIdString(User);
        return Ok(await _mediator.Send(new GetBankReconciliationsQuery { BankId = bankId, CurrentUserId = userId }));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "Banks.View")]
    public async Task<IActionResult> GetById(int id)
    {
        try { return Ok(await _mediator.Send(new GetBankReconciliationByIdQuery { Id = id })); }
        catch (KeyNotFoundException ex) { return NotFound(new { Error = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost]
    [Authorize(Policy = "Banks.Edit")]
    public async Task<IActionResult> Create([FromBody] CreateBankReconciliationCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Banks.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateBankReconciliationCommand command)
    {
        try
        {
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/finalize")]
    [Authorize(Policy = "JournalEntries.Post")]
    public async Task<IActionResult> Finalize(int id, [FromBody] FinalizeBankReconciliationCommand? command = null)
    {
        try
        {
            command ??= new FinalizeBankReconciliationCommand();
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
