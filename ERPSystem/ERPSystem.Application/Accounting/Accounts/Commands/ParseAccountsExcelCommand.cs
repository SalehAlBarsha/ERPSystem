using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Accounting.Accounts.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.Accounts.Commands;

public class ParseAccountsExcelCommand : IRequest<List<ParsedAccountDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseAccountsExcelCommandHandler : IRequestHandler<ParseAccountsExcelCommand, List<ParsedAccountDto>>
{
    private readonly AccountsExcelParser _parser;

    public ParseAccountsExcelCommandHandler(AccountsExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedAccountDto>> Handle(ParseAccountsExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class AccountsExcelParser : ExcelParserBase<ParsedAccountDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, AccountLookupDto> _dbAccounts = new();

    public AccountsExcelParser(IERPDbContext context, ILogger<AccountsExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    private class AccountLookupDto
    {
        public string NameAr { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string AccountType { get; set; } = string.Empty;
        public string AccountNature { get; set; } = string.Empty;
        public string? ParentCode { get; set; }
        public bool IsSummary { get; set; }
        public decimal OpeningBalance { get; set; }
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbAccounts = await _context.Accounts
            .AsNoTracking()
            .Select(a => new
            {
                Code = a.AccountCode.Trim().ToLower(),
                Lookup = new AccountLookupDto
                {
                    NameAr = a.AccountNameAr,
                    NameEn = a.AccountNameEn,
                    AccountType = a.AccountType == AccountType.Asset ? "أصول" :
                                  a.AccountType == AccountType.Liability ? "خصوم" :
                                  a.AccountType == AccountType.Equity ? "حقوق ملكية" :
                                  a.AccountType == AccountType.Revenue ? "إيرادات" :
                                  a.AccountType == AccountType.Expense ? "مصروفات" : string.Empty,
                    AccountNature = a.AccountNature == AccountNature.Debit ? "مدين" :
                                    a.AccountNature == AccountNature.Credit ? "دائن" : string.Empty,
                    ParentCode = a.ParentAccount != null ? a.ParentAccount.AccountCode : null,
                    IsSummary = a.IsSummary,
                    OpeningBalance = a.OpeningBalance
                }
            })
            .ToDictionaryAsync(x => x.Code, x => x.Lookup, cancellationToken);
    }

    protected override ParsedAccountDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedAccountDto();
        dto.AccountCode = row.Cell(1).GetString().Trim();
        dto.AccountNameAr = row.Cell(2).GetString().Trim();
        dto.AccountNameEn = row.Cell(3).GetString().Trim();
        dto.AccountType = row.Cell(4).GetString().Trim();
        dto.AccountNature = row.Cell(5).GetString().Trim();
        dto.ParentCode = row.Cell(6).GetString().Trim();
        var isSummaryStr = row.Cell(7).GetString().Trim();
        var openingBalStr = row.Cell(8).GetString().Trim();

        dto.IsSummary = isSummaryStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) || 
                        isSummaryStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                        isSummaryStr.Equals("1");

        if (!string.IsNullOrWhiteSpace(openingBalStr))
        {
            if (decimal.TryParse(openingBalStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var balance) ||
                decimal.TryParse(openingBalStr, NumberStyles.Any, CultureInfo.CurrentCulture, out balance))
            {
                dto.OpeningBalance = balance;
            }
            else
            {
                dto.AddError($"قيمة الرصيد الافتتاحي '{openingBalStr}' غير صالحة.");
            }
        }

        return dto;
    }

    protected override void ValidateRow(ParsedAccountDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrEmpty(dto.AccountCode))
        {
            dto.AddError("رمز الحساب مطلوب.");
            return;
        }

        var normCode = dto.AccountCode.ToLower();

        if (_dbAccounts.TryGetValue(normCode, out var existingAcc))
        {
            dto.IsUpdate = true;
            dto.AddWarning("رمز الحساب موجود مسبقاً، سيتم تحديث بيانات الحساب الحالي.");
            dto.ExistingAccountNameAr = existingAcc.NameAr;
            dto.ExistingAccountNameEn = existingAcc.NameEn;
            dto.ExistingAccountType = existingAcc.AccountType;
            dto.ExistingAccountNature = existingAcc.AccountNature;
            dto.ExistingParentCode = existingAcc.ParentCode;
            dto.ExistingIsSummary = existingAcc.IsSummary;
            dto.ExistingOpeningBalance = existingAcc.OpeningBalance;
        }

        if (string.IsNullOrEmpty(dto.AccountNameAr))
        {
            dto.AddError("اسم الحساب (عربي) مطلوب.");
        }

        var mappedType = MapAccountType(dto.AccountType);
        if (mappedType == null)
        {
            dto.AddError($"نوع الحساب '{dto.AccountType}' غير صالح. يجب اختيار: أصول، خصوم، حقوق ملكية، إيرادات، أو مصروفات.");
        }

        var mappedNature = MapAccountNature(dto.AccountNature);
        if (mappedNature == null)
        {
            dto.AddError($"طبيعة الحساب '{dto.AccountNature}' غير صالحة. يجب اختيار: مدين أو دائن.");
        }

        if (!string.IsNullOrEmpty(dto.ParentCode))
        {
            var normParentCode = dto.ParentCode.ToLower();
            if (!_dbAccounts.ContainsKey(normParentCode) && !seenKeys.Contains(normParentCode))
            {
                dto.AddError($"رمز الحساب الأب '{dto.ParentCode}' غير موجود في النظام ولم يتم تعريفه في السطور السابقة.");
            }
            if (normParentCode == normCode)
            {
                dto.AddError("لا يمكن جعل الحساب أباً لنفسه.");
            }
        }
    }

    protected override string? GetRowKey(ParsedAccountDto dto) => dto.AccountCode;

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
