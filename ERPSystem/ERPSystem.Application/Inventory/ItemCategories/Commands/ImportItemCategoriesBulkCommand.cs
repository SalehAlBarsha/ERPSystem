using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.ItemCategories.Commands;

public class ImportItemCategoriesBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedItemCategoryDto> Categories { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportItemCategoriesBulkCommandHandler : IRequestHandler<ImportItemCategoriesBulkCommand, ExcelImportResult>
{
    private readonly ItemCategoriesExcelImportService _importService;

    public ImportItemCategoriesBulkCommandHandler(ItemCategoriesExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportItemCategoriesBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.Categories,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class ItemCategoriesExcelImportService : ExcelImportServiceBase<ParsedItemCategoryDto>
{
    private Dictionary<string, ItemCategory> _existingCategories = new();
    private HashSet<string> _hasChildInBatch = new();

    protected override string ModuleName => "ItemCategories";

    public ItemCategoriesExcelImportService(IERPDbContext context, ILogger<ItemCategoriesExcelImportService> logger) 
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedItemCategoryDto> validItems, CancellationToken cancellationToken)
    {
        _existingCategories = await _context.ItemCategories
            .ToDictionaryAsync(c => c.Code.Trim().ToLower(), c => c, cancellationToken);

        _hasChildInBatch = validItems
            .Where(i => !string.IsNullOrEmpty(i.ParentCode))
            .Select(i => i.ParentCode!.Trim().ToLower())
            .ToHashSet();

        // Topological sort: Parents before children
        var sorted = new List<ParsedItemCategoryDto>();
        var remaining = new List<ParsedItemCategoryDto>(validItems);
        var processedCodes = _existingCategories.Keys.ToHashSet();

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
                    processedCodes.Add(item.Code.Trim().ToLower());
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

    protected override async Task<bool?> ProcessItemAsync(ParsedItemCategoryDto cat, CancellationToken cancellationToken)
    {
        int? parentId = null;
        if (!string.IsNullOrWhiteSpace(cat.ParentCode))
        {
            var normParent = cat.ParentCode.Trim().ToLower();
            if (_existingCategories.TryGetValue(normParent, out var parentCat))
            {
                parentId = parentCat.Id;
            }
        }

        var key = cat.Code.Trim().ToLower();
        if (_existingCategories.TryGetValue(key, out var existingCat))
        {
            existingCat.NameAr = cat.NameAr.Trim();
            existingCat.NameEn = cat.NameEn.Trim();
            existingCat.ParentCategoryId = parentId;
            existingCat.IsActive = cat.IsActive;
            existingCat.UpdatedAt = DateTime.UtcNow;

            _context.ItemCategories.Update(existingCat);
            return true;
        }
        else
        {
            var newCat = new ItemCategory
            {
                Code = cat.Code.Trim(),
                NameAr = cat.NameAr.Trim(),
                NameEn = cat.NameEn.Trim(),
                ParentCategoryId = parentId,
                IsActive = cat.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            _context.ItemCategories.Add(newCat);

            // Save changes immediately if this newly added category acts as a parent for another category in the batch
            if (_hasChildInBatch.Contains(key))
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            
            _existingCategories.Add(key, newCat);
            return false;
        }
    }

    protected override string GetItemDisplayKey(ParsedItemCategoryDto dto) => dto.Code;
}
