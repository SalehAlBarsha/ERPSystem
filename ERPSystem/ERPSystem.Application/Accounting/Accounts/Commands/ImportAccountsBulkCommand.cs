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
    private Dictionary<string, Account> _existingAccounts = new();
    private HashSet<string> _hasChildInBatch = new();

    protected override string ModuleName => "Accounts";

    public AccountsExcelImportService(IERPDbContext context, ILogger<AccountsExcelImportService> logger) 
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedAccountDto> validItems, CancellationToken cancellationToken)
    {
        _existingAccounts = await _context.Accounts
            .ToDictionaryAsync(a => a.AccountCode.Trim().ToLower(), a => a, cancellationToken);

        _hasChildInBatch = validItems
            .Where(i => !string.IsNullOrEmpty(i.ParentCode))
            .Select(i => i.ParentCode!.Trim().ToLower())
            .ToHashSet();

        // Topological sort
        var sorted = new List<ParsedAccountDto>();
        var remaining = new List<ParsedAccountDto>(validItems);
        var processedCodes = _existingAccounts.Keys.ToHashSet();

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
            sorted.AddRange(remaining); // Circular or missing parents
        }

        validItems.Clear();
        validItems.AddRange(sorted);
    }

    protected override async Task<bool?> ProcessItemAsync(ParsedAccountDto acc, CancellationToken cancellationToken)
    {
        int? parentId = null;
        int level = 1;
        if (!string.IsNullOrWhiteSpace(acc.ParentCode))
        {
            var normParent = acc.ParentCode.Trim().ToLower();
            if (_existingAccounts.TryGetValue(normParent, out var parentAcc))
            {
                parentId = parentAcc.Id;
                level = parentAcc.Level + 1;

                if (!parentAcc.IsSummary)
                {
                    parentAcc.IsSummary = true;
                    _context.Accounts.Update(parentAcc);
                    // Save parent right away to ensure state is persisted
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }
        }

        var key = acc.AccountCode.Trim().ToLower();
        if (_existingAccounts.TryGetValue(key, out var existingAcc))
        {
            existingAcc.AccountNameAr = acc.AccountNameAr.Trim();
            existingAcc.AccountNameEn = acc.AccountNameEn.Trim();
            existingAcc.AccountType = MapAccountType(acc.AccountType) ?? AccountType.Asset;
            existingAcc.AccountNature = MapAccountNature(acc.AccountNature) ?? AccountNature.Debit;
            existingAcc.ParentAccountId = parentId;
            existingAcc.Level = level;
            existingAcc.IsSummary = acc.IsSummary;
            existingAcc.OpeningBalance = acc.OpeningBalance;
            existingAcc.UpdatedAt = DateTime.UtcNow;

            _context.Accounts.Update(existingAcc);
            return true;
        }
        else
        {
            var newAcc = new Account
            {
                AccountCode = acc.AccountCode.Trim(),
                AccountNameAr = acc.AccountNameAr.Trim(),
                AccountNameEn = acc.AccountNameEn.Trim(),
                AccountType = MapAccountType(acc.AccountType) ?? AccountType.Asset,
                AccountNature = MapAccountNature(acc.AccountNature) ?? AccountNature.Debit,
                ParentAccountId = parentId,
                Level = level,
                IsSummary = acc.IsSummary,
                OpeningBalance = acc.OpeningBalance,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _context.Accounts.Add(newAcc);

            // Save immediately if this new account is a parent to others in the batch
            if (_hasChildInBatch.Contains(key))
            {
                await _context.SaveChangesAsync(cancellationToken);
            }

            _existingAccounts.Add(key, newAcc);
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
