using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.Items.Commands;

public class ImportItemsBulkCommand : IRequest<ImportItemsResult>
{
    public List<ParsedItemDto> Items { get; set; } = new();
}

public class ImportItemsResult
{
    public bool Success { get; set; }
    public int ImportedCount { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class ImportItemsBulkCommandHandler : IRequestHandler<ImportItemsBulkCommand, ImportItemsResult>
{
    private readonly IERPDbContext _context;

    public ImportItemsBulkCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<ImportItemsResult> Handle(ImportItemsBulkCommand request, CancellationToken cancellationToken)
    {
        var result = new ImportItemsResult { Success = true };
        var validItems = request.Items.Where(i => i.IsValid).ToList();

        if (!validItems.Any())
        {
            result.Success = false;
            result.Errors.Add("لا توجد أصناف صالحة للاستيراد.");
            return result;
        }

        try
        {
            // Prefetch lookups
            var uoms = await _context.UnitsOfMeasure.ToDictionaryAsync(u => u.Code.Trim().ToLower(), u => u, cancellationToken);
            var categories = await _context.ItemCategories.ToDictionaryAsync(c => c.NameAr.Trim().ToLower(), c => c, cancellationToken);

            foreach (var itemDto in validItems)
            {
                try
                {
                    // 1. Resolve Category (Create on the fly if not found and has name)
                    int? categoryId = null;
                    if (!string.IsNullOrWhiteSpace(itemDto.CategoryName))
                    {
                        var normCat = itemDto.CategoryName.Trim().ToLower();
                        if (categories.TryGetValue(normCat, out var existingCat))
                        {
                            categoryId = existingCat.Id;
                        }
                        else
                        {
                            var newCat = new ItemCategory
                            {
                                NameAr = itemDto.CategoryName.Trim(),
                                NameEn = itemDto.CategoryName.Trim(),
                                IsActive = true,
                                CreatedAt = DateTime.UtcNow
                            };
                            _context.ItemCategories.Add(newCat);
                            await _context.SaveChangesAsync(cancellationToken);
                            categories.Add(normCat, newCat);
                            categoryId = newCat.Id;
                        }
                    }

                    // 2. Resolve UOMs
                    int primaryUOMId = 0;
                    if (uoms.TryGetValue(itemDto.PrimaryUOMCode.Trim().ToLower(), out var primUom))
                    {
                        primaryUOMId = primUom.Id;
                    }
                    else
                    {
                        result.Errors.Add($"الصنف {itemDto.ItemCode}: وحدة القياس الأساسية غير موجودة.");
                        continue;
                    }

                    int? secondaryUOMId = null;
                    if (!string.IsNullOrWhiteSpace(itemDto.SecondaryUOMCode))
                    {
                        if (uoms.TryGetValue(itemDto.SecondaryUOMCode.Trim().ToLower(), out var secUom))
                        {
                            secondaryUOMId = secUom.Id;
                        }
                    }

                    // 3. Create or Update Item
                    var existingItem = await _context.Items
                        .FirstOrDefaultAsync(i => i.ItemCode == itemDto.ItemCode.Trim(), cancellationToken);

                    if (existingItem != null)
                    {
                        existingItem.NameAr = itemDto.NameAr.Trim();
                        existingItem.NameEn = itemDto.NameEn.Trim();
                        existingItem.Description = itemDto.Description?.Trim();
                        existingItem.Barcode = string.IsNullOrWhiteSpace(itemDto.Barcode) ? null : itemDto.Barcode.Trim();
                        existingItem.ItemType = MapItemType(itemDto.ItemType);
                        existingItem.CategoryId = categoryId;
                        existingItem.PrimaryUOMId = primaryUOMId;
                        existingItem.SecondaryUOMId = secondaryUOMId;
                        existingItem.ConversionFactor = itemDto.ConversionFactor;
                        existingItem.ReorderPoint = itemDto.ReorderPoint;
                        existingItem.ReorderQuantity = itemDto.ReorderQuantity;
                        existingItem.MaxStock = itemDto.MaxStock;
                        existingItem.TrackInventory = itemDto.TrackInventory;
                        existingItem.IsBatchTracked = itemDto.IsBatchTracked;
                        existingItem.IsSerialTracked = itemDto.IsSerialTracked;
                        existingItem.UpdatedAt = DateTime.UtcNow;
                    }
                    else
                    {
                        var newItem = new Item
                        {
                            ItemCode = itemDto.ItemCode.Trim(),
                            NameAr = itemDto.NameAr.Trim(),
                            NameEn = itemDto.NameEn.Trim(),
                            Description = itemDto.Description?.Trim(),
                            Barcode = string.IsNullOrWhiteSpace(itemDto.Barcode) ? null : itemDto.Barcode.Trim(),
                            ItemType = MapItemType(itemDto.ItemType),
                            CategoryId = categoryId,
                            PrimaryUOMId = primaryUOMId,
                            SecondaryUOMId = secondaryUOMId,
                            ConversionFactor = itemDto.ConversionFactor,
                            ReorderPoint = itemDto.ReorderPoint,
                            ReorderQuantity = itemDto.ReorderQuantity,
                            MaxStock = itemDto.MaxStock,
                            TrackInventory = itemDto.TrackInventory,
                            IsBatchTracked = itemDto.IsBatchTracked,
                            IsSerialTracked = itemDto.IsSerialTracked,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.Items.Add(newItem);
                    }
                    result.ImportedCount++;
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"خطأ عند إدخال الصنف {itemDto.ItemCode}: {ex.Message}");
                }
            }

            if (result.ImportedCount > 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add($"حدث خطأ أثناء حفظ الأصناف: {ex.Message}");
        }

        return result;
    }

    private ItemType MapItemType(string value)
    {
        return value?.Trim() switch
        {
            "مواد خام" or "RawMaterial" => ItemType.RawMaterial,
            "منتجات تامة" or "FinishedProduct" => ItemType.FinishedProduct,
            "قطع غيار" or "SparePart" => ItemType.SparePart,
            "مستلزمات مكتبية" or "OfficeSupply" => ItemType.OfficeSupply,
            "خدمات" or "Service" => ItemType.Service,
            _ => ItemType.FinishedProduct
        };
    }
}
