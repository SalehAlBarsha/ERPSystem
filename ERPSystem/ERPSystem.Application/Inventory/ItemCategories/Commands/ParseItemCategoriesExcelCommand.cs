using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using ERPSystem.Application.Common.Excel;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
    private readonly ItemCategoriesExcelParser _parser;

    public ParseItemCategoriesExcelCommandHandler(ItemCategoriesExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedItemCategoryDto>> Handle(ParseItemCategoriesExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class ItemCategoriesExcelParser : ExcelParserBase<ParsedItemCategoryDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, CategoryLookupDto> _dbCategories = new();

    public ItemCategoriesExcelParser(IERPDbContext context, ILogger<ItemCategoriesExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    private class CategoryLookupDto
    {
        public string NameAr { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string? ParentCode { get; set; }
        public bool IsActive { get; set; }
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbCategories = await _context.ItemCategories
            .AsNoTracking()
            .Where(c => !string.IsNullOrEmpty(c.Code))
            .Select(c => new
            {
                Code = c.Code.Trim().ToLower(),
                Lookup = new CategoryLookupDto
                {
                    NameAr = c.NameAr,
                    NameEn = c.NameEn,
                    ParentCode = c.ParentCategory != null ? c.ParentCategory.Code : null,
                    IsActive = c.IsActive
                }
            })
            .ToDictionaryAsync(x => x.Code, x => x.Lookup, cancellationToken);
    }

    protected override ParsedItemCategoryDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedItemCategoryDto();
        dto.Code = row.Cell(1).GetString().Trim();
        dto.NameAr = row.Cell(2).GetString().Trim();
        dto.NameEn = row.Cell(3).GetString().Trim();
        dto.ParentCode = row.Cell(4).GetString().Trim();
        var isActiveStr = row.Cell(5).GetString().Trim();

        dto.IsActive = string.IsNullOrEmpty(isActiveStr) || 
                       isActiveStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) || 
                       isActiveStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                       isActiveStr.Equals("1");

        return dto;
    }

    protected override void ValidateRow(ParsedItemCategoryDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrEmpty(dto.Code))
        {
            dto.AddError("كود التصنيف مطلوب.");
            return;
        }

        var normCode = dto.Code.ToLower();

        if (_dbCategories.TryGetValue(normCode, out var existingCat))
        {
            dto.IsUpdate = true;
            dto.AddWarning("كود التصنيف موجود مسبقاً، سيتم تحديث بيانات التصنيف الحالي.");
            dto.ExistingNameAr = existingCat.NameAr;
            dto.ExistingNameEn = existingCat.NameEn;
            dto.ExistingParentCode = existingCat.ParentCode;
            dto.ExistingIsActive = existingCat.IsActive;
        }

        if (string.IsNullOrEmpty(dto.NameAr))
        {
            dto.AddError("الاسم العربي مطلوب.");
        }

        if (!string.IsNullOrEmpty(dto.ParentCode))
        {
            var normParentCode = dto.ParentCode.ToLower();
            if (!_dbCategories.ContainsKey(normParentCode) && !seenKeys.Contains(normParentCode))
            {
                dto.AddError($"كود التصنيف الأب '{dto.ParentCode}' غير موجود في النظام ولم يتم تعريفه في السطور السابقة.");
            }
            if (normParentCode == normCode)
            {
                dto.AddError("لا يمكن جعل التصنيف أباً لنفسه.");
            }
        }
    }

    protected override string? GetRowKey(ParsedItemCategoryDto dto) => dto.Code;
}
