using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Accounting.Accounts.DTOs;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.Accounts.Commands;

public class ImportAccountsBulkCommand : IRequest<ImportAccountsResult>
{
    public List<ParsedAccountDto> Accounts { get; set; } = new();
}

public class ImportAccountsResult
{
    public bool Success { get; set; }
    public int ImportedCount { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class ImportAccountsBulkCommandHandler : IRequestHandler<ImportAccountsBulkCommand, ImportAccountsResult>
{
    private readonly IERPDbContext _context;

    public ImportAccountsBulkCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<ImportAccountsResult> Handle(ImportAccountsBulkCommand request, CancellationToken cancellationToken)
    {
        var result = new ImportAccountsResult { Success = true };
        var validAccounts = request.Accounts.Where(a => a.IsValid).ToList();

        if (!validAccounts.Any())
        {
            result.Success = false;
            result.Errors.Add("لا توجد حسابات صالحة للاستيراد.");
            return result;
        }

        try
        {
            var insertedCodes = await _context.Accounts.ToDictionaryAsync(a => a.AccountCode.Trim().ToLower(), a => a, cancellationToken);
            var remaining = new List<ParsedAccountDto>(validAccounts);
            int previousRemainingCount = -1;

            while (remaining.Any() && remaining.Count != previousRemainingCount)
            {
                previousRemainingCount = remaining.Count;
                var toInsertThisIteration = new List<ParsedAccountDto>();

                for (int i = remaining.Count - 1; i >= 0; i--)
                {
                    var acc = remaining[i];
                    
                    if (string.IsNullOrWhiteSpace(acc.ParentCode) || insertedCodes.ContainsKey(acc.ParentCode.Trim().ToLower()))
                    {
                        toInsertThisIteration.Add(acc);
                        remaining.RemoveAt(i);
                    }
                }

                if (toInsertThisIteration.Any())
                {
                    foreach (var acc in toInsertThisIteration)
                    {
                        int? parentId = null;
                        int level = 1;
                        if (!string.IsNullOrWhiteSpace(acc.ParentCode) && insertedCodes.TryGetValue(acc.ParentCode.Trim().ToLower(), out var parentAcc))
                        {
                            parentId = parentAcc.Id;
                            level = parentAcc.Level + 1;
                            
                            if (!parentAcc.IsSummary)
                            {
                                parentAcc.IsSummary = true;
                                _context.Accounts.Update(parentAcc);
                            }
                        }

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
                        await _context.SaveChangesAsync(cancellationToken);
                        
                        insertedCodes[newAcc.AccountCode.ToLower()] = newAcc;
                        result.ImportedCount++;
                    }
                }
            }

            if (remaining.Any())
            {
                result.Success = false;
                foreach (var rem in remaining)
                {
                    result.Errors.Add($"فشل استيراد الحساب {rem.AccountCode} بسبب وجود اعتمادية دائرية أو كود أب غير موجود.");
                }
            }
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add($"حدث خطأ أثناء حفظ الحسابات: {ex.Message}");
        }

        return result;
    }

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
