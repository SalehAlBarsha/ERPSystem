using ERPSystem.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AccountsController : ControllerBase
{
    private readonly ERPDbContext _context;

    public AccountsController(ERPDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetAccounts()
    {
        // For testing/viewing the DB structure temporarily
        var accounts = await _context.Accounts
            .OrderBy(a => a.AccountCode)
            .Select(a => new 
            {
                a.Id,
                a.AccountCode,
                a.AccountNameAr,
                a.AccountNameEn,
                Type = a.AccountType.ToString(),
                Nature = a.AccountNature.ToString(),
                a.IsSummary,
                a.CreatedAt
            })
            .ToListAsync();
            
        return Ok(accounts);
    }
}
