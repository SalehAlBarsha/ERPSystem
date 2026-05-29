using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Accounting.Accounts.DTOs;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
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
    private readonly IERPDbContext _context;

    public ParseAccountsExcelCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<ParsedAccountDto>> Handle(ParseAccountsExcelCommand request, CancellationToken cancellationToken)
    {
        var result = new List<ParsedAccountDto>();

        if (request.FileContent == null || request.FileContent.Length == 0)
        {
            return result;
        }

        try
        {
            using var stream = new MemoryStream(request.FileContent);
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();

            if (worksheet == null)
            {
                return result;
            }

            // Skip header row
            var rows = worksheet.RangeUsed().RowsUsed().Skip(1);
            
            var existingCodes = await _context.Accounts.Select(a => a.AccountCode.Trim().ToLower()).ToListAsync(cancellationToken);
            var seenCodesInExcel = new HashSet<string>();

            foreach (var row in rows)
            {
                var dto = new ParsedAccountDto();
                try
                {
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

                    if (decimal.TryParse(openingBalStr, out var balance))
                    {
                        dto.OpeningBalance = balance;
                    }

                    // Validation
                    if (string.IsNullOrEmpty(dto.AccountCode))
                    {
                        dto.ValidationErrors.Add("رمز الحساب مطلوب.");
                        dto.IsValid = false;
                    }
                    else
                    {
                        var normCode = dto.AccountCode.ToLower();
                        if (existingCodes.Contains(normCode))
                        {
                            dto.ValidationErrors.Add($"رمز الحساب '{dto.AccountCode}' موجود مسبقاً في دليل الحسابات.");
                            dto.IsValid = false;
                        }
                        if (seenCodesInExcel.Contains(normCode))
                        {
                            dto.ValidationErrors.Add($"رمز الحساب '{dto.AccountCode}' مكرر داخل ملف الإكسيل.");
                            dto.IsValid = false;
                        }
                        seenCodesInExcel.Add(normCode);
                    }

                    if (string.IsNullOrEmpty(dto.AccountNameAr))
                    {
                        dto.ValidationErrors.Add("اسم الحساب (عربي) مطلوب.");
                        dto.IsValid = false;
                    }

                    var mappedType = MapAccountType(dto.AccountType);
                    if (mappedType == null)
                    {
                        dto.ValidationErrors.Add($"نوع الحساب '{dto.AccountType}' غير صالح. يجب اختيار: أصول، خصوم، حقوق ملكية، إيرادات، أو مصروفات.");
                        dto.IsValid = false;
                    }

                    var mappedNature = MapAccountNature(dto.AccountNature);
                    if (mappedNature == null)
                    {
                        dto.ValidationErrors.Add($"طبيعة الحساب '{dto.AccountNature}' غير صالحة. يجب اختيار: مدين أو دائن.");
                        dto.IsValid = false;
                    }

                    if (!string.IsNullOrEmpty(dto.ParentCode))
                    {
                        var normParentCode = dto.ParentCode.ToLower();
                        if (!existingCodes.Contains(normParentCode) && !seenCodesInExcel.Contains(normParentCode))
                        {
                            dto.ValidationErrors.Add($"رمز الحساب الأب '{dto.ParentCode}' غير موجود في النظام ولم يتم تعريفه في السطور السابقة.");
                            dto.IsValid = false;
                        }
                        if (normParentCode == dto.AccountCode.ToLower())
                        {
                            dto.ValidationErrors.Add("لا يمكن جعل الحساب أباً لنفسه.");
                            dto.IsValid = false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    dto.ValidationErrors.Add($"حدث خطأ أثناء قراءة السطر: {ex.Message}");
                    dto.IsValid = false;
                }

                result.Add(dto);
            }
        }
        catch (Exception ex)
        {
            // Return empty list or what was parsed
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
