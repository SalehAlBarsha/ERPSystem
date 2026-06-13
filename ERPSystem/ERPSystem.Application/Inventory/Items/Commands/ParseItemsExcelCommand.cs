using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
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

namespace ERPSystem.Application.Inventory.Items.Commands;

public class ParseItemsExcelCommand : IRequest<List<ParsedItemDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseItemsExcelCommandHandler : IRequestHandler<ParseItemsExcelCommand, List<ParsedItemDto>>
{
    private readonly ItemsExcelParser _parser;

    public ParseItemsExcelCommandHandler(ItemsExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedItemDto>> Handle(ParseItemsExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class ItemsExcelParser : ExcelParserBase<ParsedItemDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, ItemLookupDto> _dbItems = new();
    private HashSet<string> _allDbBarcodes = new();
    private Dictionary<string, int> _uoms = new();
    private Dictionary<string, int> _categories = new();

    public ItemsExcelParser(IERPDbContext context, ILogger<ItemsExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    private class ItemLookupDto
    {
        public string NameAr { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public Domain.Inventory.Enums.ItemType ItemType { get; set; }
        public string? CategoryName { get; set; }
        public string PrimaryUOMCode { get; set; } = string.Empty;
        public string? SecondaryUOMCode { get; set; }
        public decimal ConversionFactor { get; set; }
        public bool TrackInventory { get; set; }
        public bool IsBatchTracked { get; set; }
        public bool IsSerialTracked { get; set; }
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        _dbItems = await _context.Items
            .AsNoTracking()
            .Select(i => new
            {
                ItemCode = i.ItemCode.Trim().ToLower(),
                Lookup = new ItemLookupDto
                {
                    NameAr = i.NameAr,
                    NameEn = i.NameEn,
                    Barcode = i.Barcode,
                    ItemType = i.ItemType,
                    CategoryName = i.Category != null ? i.Category.NameAr : null,
                    PrimaryUOMCode = i.PrimaryUOM.Code,
                    SecondaryUOMCode = i.SecondaryUOM != null ? i.SecondaryUOM.Code : null,
                    ConversionFactor = i.ConversionFactor,
                    TrackInventory = i.TrackInventory,
                    IsBatchTracked = i.IsBatchTracked,
                    IsSerialTracked = i.IsSerialTracked
                }
            })
            .ToDictionaryAsync(x => x.ItemCode, x => x.Lookup, cancellationToken);

        var existingBarcodes = _dbItems.Values
            .Where(i => !string.IsNullOrEmpty(i.Barcode))
            .Select(i => i.Barcode!.Trim().ToLower())
            .ToHashSet();

        var secondaryBarcodes = await _context.ItemBarcodes
            .AsNoTracking()
            .Select(b => b.Barcode.Trim().ToLower())
            .ToListAsync(cancellationToken);

        _allDbBarcodes = existingBarcodes.Union(secondaryBarcodes).ToHashSet();

        _uoms = await _context.UnitsOfMeasure
            .AsNoTracking()
            .Select(u => new { Code = u.Code.Trim().ToLower(), u.Id })
            .ToDictionaryAsync(u => u.Code, u => u.Id, cancellationToken);

        _categories = await _context.ItemCategories
            .AsNoTracking()
            .Select(c => new { Name = c.NameAr.Trim().ToLower(), c.Id })
            .ToDictionaryAsync(c => c.Name, c => c.Id, cancellationToken);
    }

    protected override ParsedItemDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedItemDto();
        dto.ItemCode = row.Cell(1).GetString().Trim();
        dto.NameAr = row.Cell(2).GetString().Trim();
        dto.NameEn = row.Cell(3).GetString().Trim();
        dto.Description = row.Cell(4).GetString().Trim();
        dto.Barcode = row.Cell(5).GetString().Trim();
        dto.ItemType = row.Cell(6).GetString().Trim();
        dto.CategoryName = row.Cell(7).GetString().Trim();
        dto.PrimaryUOMCode = row.Cell(8).GetString().Trim();
        dto.SecondaryUOMCode = row.Cell(9).GetString().Trim();
        
        var conversionFactorStr = row.Cell(10).GetString().Trim();
        var reorderPointStr = row.Cell(11).GetString().Trim();
        var reorderQtyStr = row.Cell(12).GetString().Trim();
        var maxStockStr = row.Cell(13).GetString().Trim();
        var trackInventoryStr = row.Cell(14).GetString().Trim();
        var isBatchTrackedStr = row.Cell(15).GetString().Trim();
        var isSerialTrackedStr = row.Cell(16).GetString().Trim();

        if (decimal.TryParse(conversionFactorStr, out var convFactor)) dto.ConversionFactor = convFactor;
        else dto.ConversionFactor = 1;

        if (decimal.TryParse(reorderPointStr, out var rp)) dto.ReorderPoint = rp;
        if (decimal.TryParse(reorderQtyStr, out var rq)) dto.ReorderQuantity = rq;
        if (decimal.TryParse(maxStockStr, out var ms)) dto.MaxStock = ms;

        dto.TrackInventory = string.IsNullOrEmpty(trackInventoryStr) || 
                             trackInventoryStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) || 
                             trackInventoryStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                             trackInventoryStr.Equals("1");

        dto.IsBatchTracked = isBatchTrackedStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) || 
                             isBatchTrackedStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                             isBatchTrackedStr.Equals("1");

        dto.IsSerialTracked = isSerialTrackedStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) || 
                              isSerialTrackedStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                              isSerialTrackedStr.Equals("1");
        
        return dto;
    }

    protected override void ValidateRow(ParsedItemDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrEmpty(dto.ItemCode))
        {
            dto.AddError("كود الصنف مطلوب.");
        }
        else
        {
            var normalizedCode = dto.ItemCode.ToLower();
            if (_dbItems.TryGetValue(normalizedCode, out var existingItem))
            {
                dto.IsUpdate = true;
                dto.AddWarning("كود الصنف موجود مسبقاً، سيتم تحديث بيانات الصنف الحالي.");
                dto.ExistingNameAr = existingItem.NameAr;
                dto.ExistingNameEn = existingItem.NameEn;
                dto.ExistingBarcode = existingItem.Barcode;
                dto.ExistingItemType = existingItem.ItemType switch
                {
                    Domain.Inventory.Enums.ItemType.RawMaterial => "مواد خام",
                    Domain.Inventory.Enums.ItemType.FinishedProduct => "منتجات تامة",
                    Domain.Inventory.Enums.ItemType.SparePart => "قطع غيار",
                    Domain.Inventory.Enums.ItemType.OfficeSupply => "مستلزمات مكتبية",
                    Domain.Inventory.Enums.ItemType.Service => "خدمات",
                    _ => "منتجات تامة"
                };
                dto.ExistingCategoryName = existingItem.CategoryName;
                dto.ExistingPrimaryUOMCode = existingItem.PrimaryUOMCode;
                dto.ExistingSecondaryUOMCode = existingItem.SecondaryUOMCode;
                dto.ExistingConversionFactor = existingItem.ConversionFactor;
                dto.ExistingTrackInventory = existingItem.TrackInventory;
                dto.ExistingIsBatchTracked = existingItem.IsBatchTracked;
                dto.ExistingIsSerialTracked = existingItem.IsSerialTracked;
            }
        }

        if (string.IsNullOrEmpty(dto.NameAr))
        {
            dto.AddError("الاسم العربي مطلوب.");
        }

        if (string.IsNullOrEmpty(dto.NameEn))
        {
            dto.AddError("الاسم الإنجليزي مطلوب.");
        }

        if (!string.IsNullOrEmpty(dto.Barcode))
        {
            var normalizedBarcode = dto.Barcode.ToLower();
            bool isOwnBarcode = dto.IsUpdate && _dbItems.TryGetValue(dto.ItemCode.ToLower(), out var item) && item.Barcode?.ToLower() == normalizedBarcode;
            if (!isOwnBarcode && _allDbBarcodes.Contains(normalizedBarcode))
            {
                dto.AddError($"الباركود '{dto.Barcode}' مستخدم مسبقاً في النظام.");
            }
        }

        if (string.IsNullOrEmpty(dto.PrimaryUOMCode))
        {
            dto.AddError("وحدة القياس الأساسية مطلوبة.");
        }
        else if (!_uoms.ContainsKey(dto.PrimaryUOMCode.ToLower()))
        {
            dto.AddError($"وحدة القياس الأساسية '{dto.PrimaryUOMCode}' غير معرفة في النظام.");
        }

        if (!string.IsNullOrEmpty(dto.SecondaryUOMCode) && !_uoms.ContainsKey(dto.SecondaryUOMCode.ToLower()))
        {
            dto.AddError($"وحدة القياس الثانوية '{dto.SecondaryUOMCode}' غير معرفة في النظام.");
        }

        if (!string.IsNullOrEmpty(dto.CategoryName) && !_categories.ContainsKey(dto.CategoryName.ToLower()))
        {
            dto.AddWarning($"القسم '{dto.CategoryName}' غير موجود وسيتم إنشاؤه تلقائياً.");
        }

        if (dto.IsBatchTracked && dto.IsSerialTracked)
        {
            dto.AddError("لا يمكن تفعيل تتبع الدفعات وتتبع الأرقام التسلسلية معاً لنفس الصنف.");
        }
    }

    protected override string? GetRowKey(ParsedItemDto dto) => dto.ItemCode;
}
