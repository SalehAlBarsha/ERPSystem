using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Accounting.Accounts.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.Accounts.Commands;

public class ImportAccountsBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedAccountDto> Accounts { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportAccountsBulkCommandHandler : IRequestHandler<ImportAccountsBulkCommand, ExcelImportResult>
{
    private readonly AccountsExcelImportService _importService;

    public ImportAccountsBulkCommandHandler(AccountsExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportAccountsBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.Accounts,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class AccountsExcelImportService : ExcelImportServiceBase<ParsedAccountDto>
{
    private Dictionary<string, int> _existingAccountIds = new();
    private HashSet<string> _hasChildInBatch = new();
    private HashSet<string> _unresolvableCodes = new();

    protected override string ModuleName => "Accounts";

    public AccountsExcelImportService(IERPDbContext context, ILogger<AccountsExcelImportService> logger) 
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedAccountDto> validItems, CancellationToken cancellationToken)
    {
        _existingAccountIds = await _context.Accounts
            .AsNoTracking()
            .ToDictionaryAsync(a => a.AccountCode.Trim().ToLower(), a => a.Id, cancellationToken);

        _hasChildInBatch = validItems
            .Where(i => !string.IsNullOrEmpty(i.ParentCode))
            .Select(i => i.ParentCode!.Trim().ToLower())
            .ToHashSet();

        _unresolvableCodes.Clear();

        // Topological sort
        var sorted = new List<ParsedAccountDto>();
        var remaining = new List<ParsedAccountDto>(validItems);
        var processedCodes = _existingAccountIds.Keys.ToHashSet();

        int previousCount = -1;
        while (remaining.Count > 0 && remaining.Count != previousCount)
        {
            previousCount = remaining.Count;
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                var item = remaining[i];
                if (string.IsNullOrWhiteSpace(item.ParentCode) || processedCodes.Contains(item.ParentCode.Trim().ToLower()))
                {
                    sorted.Add(item);
                    processedCodes.Add(item.AccountCode.Trim().ToLower());
                    remaining.RemoveAt(i);
                }
            }
        }

        if (remaining.Count > 0)
        {
            foreach (var rem in remaining)
            {
                _unresolvableCodes.Add(rem.AccountCode.Trim().ToLower());
            }
            sorted.AddRange(remaining);
        }

        validItems.Clear();
        validItems.AddRange(sorted);
    }

    protected override async Task<bool?> ProcessItemAsync(ParsedAccountDto acc, CancellationToken cancellationToken)
    {
        var key = acc.AccountCode.Trim().ToLower();
        if (_unresolvableCodes.Contains(key))
            throw new Exception($"الحساب '{acc.AccountCode}' يحتوي على ارتباط دائري أو حساب أب مفقود ({acc.ParentCode}).");

        var mappedType = MapAccountType(acc.AccountType);
        if (mappedType == null)
            throw new Exception($"نوع الحساب '{acc.AccountType}' غير صالح للحساب '{acc.AccountCode}'.");

        var mappedNature = MapAccountNature(acc.AccountNature);
        if (mappedNature == null)
            throw new Exception($"طبيعة الحساب '{acc.AccountNature}' غير صالحة للحساب '{acc.AccountCode}'.");

        if (acc.IsSummary && acc.OpeningBalance != 0)
            throw new Exception($"لا يمكن تعيين رصيد افتتاحي للحساب التجميعي '{acc.AccountCode}'.");

        int? parentId = null;
        int level = 1;
        if (!string.IsNullOrWhiteSpace(acc.ParentCode))
        {
            var normParent = acc.ParentCode.Trim().ToLower();
            if (!_existingAccountIds.TryGetValue(normParent, out var pId))
                throw new Exception($"الحساب الأب '{acc.ParentCode}' غير موجود للحساب '{acc.AccountCode}'.");

            var parentAcc = await _context.Accounts.FindAsync(new object[] { pId }, cancellationToken);
            if (parentAcc == null)
                throw new Exception($"الحساب الأب '{acc.ParentCode}' غير موجود.");

            parentId = parentAcc.Id;
            level = parentAcc.Level + 1;

            if (!parentAcc.IsSummary)
            {
                bool parentHasEntries = await _context.JournalEntryLines.AnyAsync(l => l.AccountId == parentAcc.Id, cancellationToken);
                if (parentHasEntries || parentAcc.OpeningBalance != 0)
                    throw new Exception($"لا يمكن تحويل الحساب '{parentAcc.AccountCode}' إلى تجميعي لوجود قيود أو رصيد افتتاحي عليه.");

                parentAcc.IsSummary = true;
                parentAcc.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        if (_existingAccountIds.TryGetValue(key, out var existingId))
        {
            var existingAcc = await _context.Accounts.FindAsync(new object[] { existingId }, cancellationToken);
            if (existingAcc == null)
                throw new Exception($"الحساب '{acc.AccountCode}' غير موجود.");

            bool hasChildren = await _context.Accounts.AnyAsync(a => a.ParentAccountId == existingId, cancellationToken);
            bool hasEntries = await _context.JournalEntryLines.AnyAsync(l => l.AccountId == existingId, cancellationToken);

            if (!acc.IsSummary && hasChildren)
                throw new Exception($"لا يمكن إلغاء صفة التجميع للحساب '{acc.AccountCode}' لوجود حسابات فرعية.");

            if (acc.IsSummary && !existingAcc.IsSummary && hasEntries)
                throw new Exception($"لا يمكن تحويل الحساب '{acc.AccountCode}' إلى تجميعي لوجود قيود مسجلة عليه.");

            if ((existingAcc.AccountType != mappedType.Value || existingAcc.AccountNature != mappedNature.Value) && hasEntries)
                throw new Exception($"لا يمكن تغيير نوع أو طبيعة الحساب '{acc.AccountCode}' بعد تسجيل قيود عليه.");

            existingAcc.AccountNameAr = acc.AccountNameAr.Trim();
            existingAcc.AccountNameEn = acc.AccountNameEn.Trim();
            existingAcc.AccountType = mappedType.Value;
            existingAcc.AccountNature = mappedNature.Value;
            existingAcc.ParentAccountId = parentId;
            existingAcc.Level = level;
            existingAcc.IsSummary = acc.IsSummary;
            existingAcc.OpeningBalance = acc.IsSummary ? 0m : acc.OpeningBalance;
            existingAcc.UpdatedAt = DateTime.UtcNow;

            return true;
        }
        else
        {
            var newAcc = new Account
            {
                AccountCode = acc.AccountCode.Trim(),
                AccountNameAr = acc.AccountNameAr.Trim(),
                AccountNameEn = acc.AccountNameEn.Trim(),
                AccountType = mappedType.Value,
                AccountNature = mappedNature.Value,
                ParentAccountId = parentId,
                Level = level,
                IsSummary = acc.IsSummary,
                OpeningBalance = acc.IsSummary ? 0m : acc.OpeningBalance,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _context.Accounts.Add(newAcc);

            await _context.SaveChangesAsync(cancellationToken);
            _existingAccountIds[key] = newAcc.Id;
            return false;
        }
    }

    protected override string GetItemDisplayKey(ParsedAccountDto dto) => dto.AccountCode;

    private AccountType? MapAccountType(string value)
    {
        return value?.Trim() switch
        {
            "أصول" or "Assets" or "Asset" => AccountType.Asset,
            "خصوم" or "Liabilities" or "Liability" => AccountType.Liability,
            "حقوق ملكية" or "Equity" => AccountType.Equity,
            "إيرادات" or "Revenues" or "Revenue" => AccountType.Revenue,
            "مصروفات" or "Expenses" or "Expense" => AccountType.Expense,
            _ => null
        };
    }

    private AccountNature? MapAccountNature(string value)
    {
        return value?.Trim() switch
        {
            "مدين" or "Debit" => AccountNature.Debit,
            "دائن" or "Credit" => AccountNature.Credit,
            _ => null
        };
    }
}
