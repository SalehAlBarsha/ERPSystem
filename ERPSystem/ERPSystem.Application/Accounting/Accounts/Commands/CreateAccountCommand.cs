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
    public CashFlowCategory CashFlowCategory { get; set; } = CashFlowCategory.Auto;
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
        if (string.IsNullOrWhiteSpace(request.AccountNameAr))
            throw new Exception("اسم الحساب بالعربية مطلوب.");

        if (!Enum.IsDefined(typeof(AccountType), request.AccountType))
            throw new Exception("نوع الحساب غير صالح.");

        if (!Enum.IsDefined(typeof(AccountNature), request.AccountNature))
            throw new Exception("طبيعة الحساب غير صالحة.");

        if (request.IsSummary && request.OpeningBalance != 0)
            throw new Exception("لا يمكن إدخال رصيد افتتاحي لحساب تجميعي.");

        int level = 1;
        string accountCode = request.AccountCode?.Trim() ?? string.Empty;

        if (request.ParentAccountId.HasValue)
        {
            var parent = await _context.Accounts.FindAsync(new object[] { request.ParentAccountId.Value }, cancellationToken);
            if (parent == null)
                throw new Exception("الحساب الأب غير موجود.");

            if (!parent.IsActive)
                throw new Exception("لا يمكن إضافة حساب فرعي لحساب أب غير نشط.");

            if (parent.AccountType != request.AccountType)
                throw new Exception("نوع الحساب الفرعي يجب أن يطابق نوع الحساب الأب.");

            if (!parent.IsSummary)
            {
                bool parentHasEntries = await _context.JournalEntryLines.AnyAsync(l => l.AccountId == parent.Id, cancellationToken);
                if (parentHasEntries)
                    throw new Exception($"لا يمكن تحويل الحساب الأب ({parent.AccountNameAr}) إلى حساب تجميعي لوجود قيود محاسبية مسجلة عليه.");

                if (parent.OpeningBalance != 0)
                    throw new Exception($"لا يمكن تحويل الحساب الأب ({parent.AccountNameAr}) إلى حساب تجميعي لوجود رصيد افتتاحي مسجل عليه.");

                parent.IsSummary = true;
                parent.UpdatedAt = DateTime.UtcNow;
            }

            level = parent.Level + 1;

            if (string.IsNullOrWhiteSpace(accountCode))
            {
                accountCode = await GenerateNextChildCode(parent.Id, parent.AccountCode, cancellationToken);
            }
        }
        else if (string.IsNullOrWhiteSpace(accountCode))
        {
            throw new Exception("رمز الحساب مطلوب للحسابات الرئيسية.");
        }

        // Final uniqueness check
        if (await _context.Accounts.AnyAsync(a => a.AccountCode == accountCode, cancellationToken))
        {
            throw new Exception($"رمز الحساب {accountCode} موجود مسبقاً.");
        }

        var account = new Account
        {
            AccountCode = accountCode,
            AccountNameAr = request.AccountNameAr.Trim(),
            AccountNameEn = request.AccountNameEn?.Trim() ?? string.Empty,
            AccountType = request.AccountType,
            AccountNature = request.AccountNature,
            ParentAccountId = request.ParentAccountId,
            Level = level,
            IsSummary = request.IsSummary,
            OpeningBalance = request.IsSummary ? 0m : request.OpeningBalance,
            CashFlowCategory = Enum.IsDefined(typeof(CashFlowCategory), request.CashFlowCategory) ? request.CashFlowCategory : CashFlowCategory.Auto,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.Accounts.Add(account);
        await _context.SaveChangesAsync(cancellationToken);

        return account.Id;
    }

    private async Task<string> GenerateNextChildCode(int parentId, string parentCode, CancellationToken cancellationToken)
    {
        var existingCodes = await _context.Accounts
            .AsNoTracking()
            .Where(a => a.ParentAccountId == parentId)
            .Select(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        int nextNumber = 1;
        if (existingCodes.Any())
        {
            var maxSuffix = existingCodes
                .Select(code => code.StartsWith(parentCode) ? code.Substring(parentCode.Length) : code)
                .Where(suffix => int.TryParse(suffix, out _))
                .Select(suffix => int.Parse(suffix))
                .DefaultIfEmpty(0)
                .Max();
            nextNumber = maxSuffix + 1;
        }

        var candidate = parentCode + nextNumber.ToString("D2");
        while (await _context.Accounts.AnyAsync(a => a.AccountCode == candidate, cancellationToken))
        {
            nextNumber++;
            candidate = parentCode + nextNumber.ToString("D2");
        }
        return candidate;
    }
}
