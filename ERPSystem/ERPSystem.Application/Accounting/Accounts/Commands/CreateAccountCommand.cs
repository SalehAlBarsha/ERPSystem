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
        int level = 1;
        string accountCode = request.AccountCode;

        if (request.ParentAccountId.HasValue)
        {
            var parent = await _context.Accounts.FindAsync(new object[] { request.ParentAccountId.Value }, cancellationToken);
            if (parent == null)
                throw new Exception("الحساب الأب غير موجود.");

            level = parent.Level + 1;

            // Auto-generate child code: parentCode + next two-digit sequence
            accountCode = await GenerateNextChildCode(parent.AccountCode, cancellationToken);

            // Mark parent as summary
            parent.IsSummary = true;
        }

        // Final uniqueness check
        if (await _context.Accounts.AnyAsync(a => a.AccountCode == accountCode, cancellationToken))
        {
            throw new Exception($"رمز الحساب {accountCode} موجود مسبقاً.");
        }

        var account = new Account
        {
            AccountCode = accountCode,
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

    /// <summary>
    /// Generates the next child account code based on parent code.
    /// Example: Parent "1" → children "101", "102", "103"...
    /// Example: Parent "101" → children "10101", "10102"...
    /// </summary>
    private async Task<string> GenerateNextChildCode(string parentCode, CancellationToken cancellationToken)
    {
        var existingChildren = await _context.Accounts
            .Where(a => a.AccountCode.StartsWith(parentCode) && a.AccountCode.Length == parentCode.Length + 2)
            .Select(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        int nextNumber = 1;
        if (existingChildren.Any())
        {
            var maxSuffix = existingChildren
                .Select(code => code.Substring(parentCode.Length))
                .Where(suffix => int.TryParse(suffix, out _))
                .Select(suffix => int.Parse(suffix))
                .DefaultIfEmpty(0)
                .Max();
            nextNumber = maxSuffix + 1;
        }

        return parentCode + nextNumber.ToString("D2");
    }
}
