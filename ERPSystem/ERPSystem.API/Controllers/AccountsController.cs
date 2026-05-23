using ERPSystem.Application.Accounting.Accounts.Commands;
using ERPSystem.Application.Accounting.Accounts.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AccountsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AccountsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Accounts.View")]
    public async Task<IActionResult> GetAccounts()
    {
        var query = new GetAccountsQuery();
        bool isAdmin = User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام") || User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value == "admin";
        if (!isAdmin)
        {
            query.UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        }
        var accounts = await _mediator.Send(query);
        return Ok(accounts);
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Accounts.Create")]
    public async Task<IActionResult> CreateAccount([FromBody] CreateAccountCommand command)
    {
        try
        {
            var accountId = await _mediator.Send(command);
            return Ok(new { Id = accountId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("next-code/{parentId}")]
    public async Task<IActionResult> GetNextAccountCode(int parentId)
    {
        var accounts = (await _mediator.Send(new GetAccountsQuery())).ToList();
        var parent = accounts.FirstOrDefault(a => a.Id == parentId);
        if (parent == null)
            return NotFound("الحساب الأب غير موجود");

        var children = accounts
            .Where(a => a.AccountCode.StartsWith(parent.AccountCode) && a.AccountCode.Length == parent.AccountCode.Length + 2)
            .ToList();

        int nextNumber = 1;
        if (children.Any())
        {
            var maxSuffix = children
                .Select(c => c.AccountCode.Substring(parent.AccountCode.Length))
                .Where(s => int.TryParse(s, out _))
                .Select(s => int.Parse(s))
                .DefaultIfEmpty(0)
                .Max();
            nextNumber = maxSuffix + 1;
        }

        var nextCode = parent.AccountCode + nextNumber.ToString("D2");
        return Ok(new { NextCode = nextCode });
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Accounts.Edit")]
    public async Task<IActionResult> UpdateAccount(int id, [FromBody] UpdateAccountCommand command)
    {
        try
        {
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Accounts.Delete")]
    public async Task<IActionResult> DeleteAccount(int id)
    {
        try
        {
            await _mediator.Send(new DeleteAccountCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
