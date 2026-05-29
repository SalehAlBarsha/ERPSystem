using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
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
    private readonly IERPDbContext _context;

    public ParseItemsExcelCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<ParsedItemDto>> Handle(ParseItemsExcelCommand request, CancellationToken cancellationToken)
    {
        var result = new List<ParsedItemDto>();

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

            var rows = worksheet.RangeUsed().RowsUsed().Skip(1); // Skip header row
            
            // Prefetch lookups to avoid N+1 queries
            var dbItems = await _context.Items
                .Include(i => i.Category)
                .Include(i => i.PrimaryUOM)
                .Include(i => i.SecondaryUOM)
                .ToDictionaryAsync(i => i.ItemCode.Trim().ToLower(), cancellationToken);

            var existingItemCodes = dbItems.Keys.ToHashSet();
            var existingBarcodes = dbItems.Values.Where(i => !string.IsNullOrEmpty(i.Barcode)).Select(i => i.Barcode!.Trim().ToLower()).ToHashSet();
            var secondaryBarcodes = await _context.ItemBarcodes.Select(b => b.Barcode.Trim().ToLower()).ToListAsync(cancellationToken);
            var allDbBarcodes = existingBarcodes.Union(secondaryBarcodes).ToHashSet();

            var uoms = await _context.UnitsOfMeasure.ToDictionaryAsync(u => u.Code.Trim().ToLower(), u => u.Id, cancellationToken);
            var categories = await _context.ItemCategories.ToDictionaryAsync(c => c.NameAr.Trim().ToLower(), c => c.Id, cancellationToken);

            var seenCodesInExcel = new HashSet<string>();
            var seenBarcodesInExcel = new HashSet<string>();

            foreach (var row in rows)
            {
                var dto = new ParsedItemDto();
                try
                {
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

                    // Parse numeric and boolean values safely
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

                    // Validation Logic
                    if (string.IsNullOrEmpty(dto.ItemCode))
                    {
                        dto.ValidationErrors.Add("كود الصنف مطلوب.");
                        dto.IsValid = false;
                    }
                    else
                    {
                        var normalizedCode = dto.ItemCode.ToLower();
                        if (dbItems.TryGetValue(normalizedCode, out var existingItem))
                        {
                            dto.IsUpdate = true;
                            dto.ValidationErrors.Add("تنبيه: كود الصنف موجود مسبقاً، سيتم تحديث بيانات الصنف الحالي.");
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
                            dto.ExistingCategoryName = existingItem.Category?.NameAr;
                            dto.ExistingPrimaryUOMCode = existingItem.PrimaryUOM.Code;
                            dto.ExistingSecondaryUOMCode = existingItem.SecondaryUOM?.Code;
                            dto.ExistingConversionFactor = existingItem.ConversionFactor;
                            dto.ExistingTrackInventory = existingItem.TrackInventory;
                            dto.ExistingIsBatchTracked = existingItem.IsBatchTracked;
                            dto.ExistingIsSerialTracked = existingItem.IsSerialTracked;
                        }
                        if (seenCodesInExcel.Contains(normalizedCode))
                        {
                            dto.ValidationErrors.Add($"كود الصنف '{dto.ItemCode}' مكرر داخل ملف الإكسيل.");
                            dto.IsValid = false;
                        }
                        seenCodesInExcel.Add(normalizedCode);
                    }

                    if (string.IsNullOrEmpty(dto.NameAr))
                    {
                        dto.ValidationErrors.Add("الاسم العربي مطلوب.");
                        dto.IsValid = false;
                    }

                    if (string.IsNullOrEmpty(dto.NameEn))
                    {
                        dto.ValidationErrors.Add("الاسم الإنجليزي مطلوب.");
                        dto.IsValid = false;
                    }

                    if (!string.IsNullOrEmpty(dto.Barcode))
                    {
                        var normalizedBarcode = dto.Barcode.ToLower();
                        bool isOwnBarcode = dto.IsUpdate && dbItems.TryGetValue(dto.ItemCode.ToLower(), out var item) && item.Barcode?.ToLower() == normalizedBarcode;
                        if (!isOwnBarcode && allDbBarcodes.Contains(normalizedBarcode))
                        {
                            dto.ValidationErrors.Add($"الباركود '{dto.Barcode}' مستخدم مسبقاً في النظام.");
                            dto.IsValid = false;
                        }
                        if (seenBarcodesInExcel.Contains(normalizedBarcode))
                        {
                            dto.ValidationErrors.Add($"الباركود '{dto.Barcode}' مكرر داخل ملف الإكسيل.");
                            dto.IsValid = false;
                        }
                        seenBarcodesInExcel.Add(normalizedBarcode);
                    }

                    if (string.IsNullOrEmpty(dto.PrimaryUOMCode))
                    {
                        dto.ValidationErrors.Add("وحدة القياس الأساسية مطلوبة.");
                        dto.IsValid = false;
                    }
                    else if (!uoms.ContainsKey(dto.PrimaryUOMCode.ToLower()))
                    {
                        dto.ValidationErrors.Add($"وحدة القياس الأساسية '{dto.PrimaryUOMCode}' غير معرفة في النظام.");
                        dto.IsValid = false;
                    }

                    if (!string.IsNullOrEmpty(dto.SecondaryUOMCode) && !uoms.ContainsKey(dto.SecondaryUOMCode.ToLower()))
                    {
                        dto.ValidationErrors.Add($"وحدة القياس الثانوية '{dto.SecondaryUOMCode}' غير معرفة في النظام.");
                        dto.IsValid = false;
                    }

                    if (!string.IsNullOrEmpty(dto.CategoryName) && !categories.ContainsKey(dto.CategoryName.ToLower()))
                    {
                        dto.ValidationErrors.Add($"تنبيه: القسم '{dto.CategoryName}' غير موجود وسيتم إنشاؤه تلقائياً.");
                        // Category not existing is warning/info in UI, but we can keep it as Valid if it's auto-created.
                    }

                    // Check both batch and serial tracking are not active together
                    if (dto.IsBatchTracked && dto.IsSerialTracked)
                    {
                        dto.ValidationErrors.Add("لا يمكن تفعيل تتبع الدفعات وتتبع الأرقام التسلسلية معاً لنفس الصنف.");
                        dto.IsValid = false;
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
            // Return what was parsed or empty
        }

        return result;
    }
}
