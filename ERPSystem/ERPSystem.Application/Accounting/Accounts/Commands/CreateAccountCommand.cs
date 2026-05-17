using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Accounts.Commands;

public class CreateAccountCommand : IRequest<int>
{
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public AccountNature AccountNature { get; set; }
    public int? ParentAccountId { get; set; }
    public bool IsSummary { get; set; }
    public decimal OpeningBalance { get; set; }
}

public class CreateAccountCommandHandler : IRequestHandler<CreateAccountCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateAccountCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateAccountCommand request, CancellationToken cancellationToken)
    {
        if (await _context.Accounts.AnyAsync(a => a.AccountCode == request.AccountCode, cancellationToken))
        {
            throw new Exception("Account Code already exists.");
        }

        int level = 1;
        if (request.ParentAccountId.HasValue)
        {
            var parent = await _context.Accounts.FindAsync(new object[] { request.ParentAccountId.Value }, cancellationToken);
            if (parent != null)
            {
                level = parent.Level + 1;
                parent.IsSummary = true; 
            }
        }

        var account = new Account
        {
            AccountCode = request.AccountCode,
            AccountNameAr = request.AccountNameAr,
            AccountNameEn = request.AccountNameEn,
            AccountType = request.AccountType,
            AccountNature = request.AccountNature,
            ParentAccountId = request.ParentAccountId,
            Level = level,
            IsSummary = request.IsSummary,
            OpeningBalance = request.OpeningBalance,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.Accounts.Add(account);
        await _context.SaveChangesAsync(cancellationToken);

        return account.Id;
    }
}
