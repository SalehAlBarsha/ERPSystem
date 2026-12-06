using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.Items.Commands;

public class ImportItemsBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedItemDto> Items { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportItemsBulkCommandHandler : IRequestHandler<ImportItemsBulkCommand, ExcelImportResult>
{
    private readonly ItemsExcelImportService _importService;

    public ImportItemsBulkCommandHandler(ItemsExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportItemsBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.Items,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class ItemsExcelImportService : ExcelImportServiceBase<ParsedItemDto>
{
    private Dictionary<string, Item> _existingItems = new();
    private Dictionary<string, ItemCategory> _categories = new();
    private Dictionary<string, UnitOfMeasure> _uoms = new();

    protected override string ModuleName => "Items";

    public ItemsExcelImportService(IERPDbContext context, ILogger<ItemsExcelImportService> logger) 
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedItemDto> validItems, CancellationToken cancellationToken)
    {
        var itemCodes = validItems.Select(i => i.ItemCode.Trim()).ToList();
        _existingItems = await _context.Items
            .Where(i => itemCodes.Contains(i.ItemCode))
            .ToDictionaryAsync(i => i.ItemCode.Trim().ToLower(), cancellationToken);

        var categoryNames = validItems
            .Where(i => !string.IsNullOrWhiteSpace(i.CategoryName))
            .Select(i => i.CategoryName!.Trim())
            .Distinct()
            .ToList();

        var existingCategories = await _context.ItemCategories
            .Where(c => categoryNames.Contains(c.NameAr))
            .ToDictionaryAsync(c => c.NameAr.Trim().ToLower(), c => c, cancellationToken);

        var missingCategoryNames = categoryNames
            .Where(name => !existingCategories.ContainsKey(name.ToLower()))
            .ToList();

        if (missingCategoryNames.Any())
        {
            var existingCodes = await _context.ItemCategories
                .AsNoTracking()
                .Select(c => c.Code)
                .ToListAsync(cancellationToken);

            int nextCatSeq = 1;
            foreach (var code in existingCodes)
            {
                if (code.StartsWith("CAT-", StringComparison.OrdinalIgnoreCase) && int.TryParse(code.Substring(4), out var num))
                {
                    if (num >= nextCatSeq) nextCatSeq = num + 1;
                }
            }

            var usedCodes = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
            var newCats = new List<ItemCategory>();
            foreach (var name in missingCategoryNames)
            {
                string catCode;
                do
                {
                    catCode = $"CAT-{nextCatSeq:D4}";
                    nextCatSeq++;
                } while (!usedCodes.Add(catCode));

                newCats.Add(new ItemCategory
                {
                    Code = catCode,
                    NameAr = name,
                    NameEn = name,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
            }

            _context.ItemCategories.AddRange(newCats);
            await _context.SaveChangesAsync(cancellationToken);

            foreach (var cat in newCats)
            {
                existingCategories.Add(cat.NameAr.ToLower(), cat);
            }
        }
        _categories = existingCategories;

        _uoms = await _context.UnitsOfMeasure
            .ToDictionaryAsync(u => u.Code.Trim().ToLower(), u => u, cancellationToken);
    }

    protected override async Task<bool?> ProcessItemAsync(ParsedItemDto itemDto, CancellationToken cancellationToken)
    {
        int? categoryId = null;
        if (!string.IsNullOrWhiteSpace(itemDto.CategoryName))
        {
            var normCat = itemDto.CategoryName.Trim().ToLower();
            if (_categories.TryGetValue(normCat, out var cat))
            {
                categoryId = cat.Id;
            }
        }

        int primaryUOMId = 0;
        if (_uoms.TryGetValue(itemDto.PrimaryUOMCode.Trim().ToLower(), out var primUom))
        {
            primaryUOMId = primUom.Id;
        }
        else
        {
            throw new InvalidOperationException($"وحدة القياس الأساسية '{itemDto.PrimaryUOMCode}' غير موجودة.");
        }

        int? secondaryUOMId = null;
        if (!string.IsNullOrWhiteSpace(itemDto.SecondaryUOMCode))
        {
            if (_uoms.TryGetValue(itemDto.SecondaryUOMCode.Trim().ToLower(), out var secUom))
            {
                secondaryUOMId = secUom.Id;
            }
        }

        var key = itemDto.ItemCode.Trim().ToLower();
        if (_existingItems.TryGetValue(key, out var existingItem))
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

            _context.Items.Update(existingItem);
            return true;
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
            _existingItems.Add(key, newItem);
            return false;
        }
    }

    protected override string GetItemDisplayKey(ParsedItemDto dto) => dto.ItemCode;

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
