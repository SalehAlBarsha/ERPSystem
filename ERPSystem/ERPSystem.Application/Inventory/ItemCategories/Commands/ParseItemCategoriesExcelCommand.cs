using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.ItemCategories.Commands;

public class ParseItemCategoriesExcelCommand : IRequest<List<ParsedItemCategoryDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseItemCategoriesExcelCommandHandler : IRequestHandler<ParseItemCategoriesExcelCommand, List<ParsedItemCategoryDto>>
{
    private readonly IERPDbContext _context;

    public ParseItemCategoriesExcelCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<ParsedItemCategoryDto>> Handle(ParseItemCategoriesExcelCommand request, CancellationToken cancellationToken)
    {
        var result = new List<ParsedItemCategoryDto>();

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
            
            var existingCodes = await _context.ItemCategories.Select(c => c.Code.Trim().ToLower()).ToListAsync(cancellationToken);
            var seenCodesInExcel = new HashSet<string>();

            foreach (var row in rows)
            {
                var dto = new ParsedItemCategoryDto();
                try
                {
                    dto.Code = row.Cell(1).GetString().Trim();
                    dto.NameAr = row.Cell(2).GetString().Trim();
                    dto.NameEn = row.Cell(3).GetString().Trim();
                    dto.ParentCode = row.Cell(4).GetString().Trim();
                    var isActiveStr = row.Cell(5).GetString().Trim();

                    dto.IsActive = string.IsNullOrEmpty(isActiveStr) || 
                                   isActiveStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) || 
                                   isActiveStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                   isActiveStr.Equals("1");

                    if (string.IsNullOrEmpty(dto.Code))
                    {
                        dto.ValidationErrors.Add("كود التصنيف مطلوب.");
                        dto.IsValid = false;
                    }
                    else
                    {
                        var normCode = dto.Code.ToLower();
                        if (existingCodes.Contains(normCode))
                        {
                            dto.ValidationErrors.Add($"كود التصنيف '{dto.Code}' موجود مسبقاً في النظام.");
                            dto.IsValid = false;
                        }
                        if (seenCodesInExcel.Contains(normCode))
                        {
                            dto.ValidationErrors.Add($"كود التصنيف '{dto.Code}' مكرر داخل ملف الإكسيل.");
                            dto.IsValid = false;
                        }
                        seenCodesInExcel.Add(normCode);
                    }

                    if (string.IsNullOrEmpty(dto.NameAr))
                    {
                        dto.ValidationErrors.Add("الاسم العربي مطلوب.");
                        dto.IsValid = false;
                    }

                    if (!string.IsNullOrEmpty(dto.ParentCode))
                    {
                        var normParentCode = dto.ParentCode.ToLower();
                        // Parent code is valid if it exists in DB or is declared earlier in this Excel sheet.
                        if (!existingCodes.Contains(normParentCode) && !seenCodesInExcel.Contains(normParentCode))
                        {
                            dto.ValidationErrors.Add($"كود التصنيف الأب '{dto.ParentCode}' غير موجود في النظام ولم يتم تعريفه في السطور السابقة.");
                            dto.IsValid = false;
                        }
                        if (normParentCode == dto.Code.ToLower())
                        {
                            dto.ValidationErrors.Add("لا يمكن جعل التصنيف أباً لنفسه.");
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
            // Fail silently or return partial parsed results
        }

        return result;
    }
}
