using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.ItemCategories.Commands;

public class ImportItemCategoriesBulkCommand : IRequest<ImportItemCategoriesResult>
{
    public List<ParsedItemCategoryDto> Categories { get; set; } = new();
}

public class ImportItemCategoriesResult
{
    public bool Success { get; set; }
    public int ImportedCount { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class ImportItemCategoriesBulkCommandHandler : IRequestHandler<ImportItemCategoriesBulkCommand, ImportItemCategoriesResult>
{
    private readonly IERPDbContext _context;

    public ImportItemCategoriesBulkCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<ImportItemCategoriesResult> Handle(ImportItemCategoriesBulkCommand request, CancellationToken cancellationToken)
    {
        var result = new ImportItemCategoriesResult { Success = true };
        var validCategories = request.Categories.Where(c => c.IsValid).ToList();

        if (!validCategories.Any())
        {
            result.Success = false;
            result.Errors.Add("لا توجد تصنيفات صالحة للاستيراد.");
            return result;
        }

        try
        {
            var insertedCodes = await _context.ItemCategories.ToDictionaryAsync(c => c.Code.Trim().ToLower(), c => c.Id, cancellationToken);
            var remaining = new List<ParsedItemCategoryDto>(validCategories);
            int previousRemainingCount = -1;

            while (remaining.Any() && remaining.Count != previousRemainingCount)
            {
                previousRemainingCount = remaining.Count;
                var toInsertThisIteration = new List<ParsedItemCategoryDto>();

                for (int i = remaining.Count - 1; i >= 0; i--)
                {
                    var cat = remaining[i];
                    
                    if (string.IsNullOrWhiteSpace(cat.ParentCode) || insertedCodes.ContainsKey(cat.ParentCode.Trim().ToLower()))
                    {
                        toInsertThisIteration.Add(cat);
                        remaining.RemoveAt(i);
                    }
                }

                if (toInsertThisIteration.Any())
                {
                    // Sort by whether they have a parent, just to be safe, though not strictly needed here
                    foreach (var cat in toInsertThisIteration)
                    {
                        int? parentId = null;
                        if (!string.IsNullOrWhiteSpace(cat.ParentCode) && insertedCodes.TryGetValue(cat.ParentCode.Trim().ToLower(), out var pId))
                        {
                            parentId = pId;
                        }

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
                        await _context.SaveChangesAsync(cancellationToken);
                        
                        insertedCodes[newCat.Code.ToLower()] = newCat.Id;
                        result.ImportedCount++;
                    }
                }
            }

            if (remaining.Any())
            {
                result.Success = false;
                foreach (var rem in remaining)
                {
                    result.Errors.Add($"فشل استيراد التصنيف {rem.Code} بسبب وجود اعتمادية دائرية أو كود أب غير موجود.");
                }
            }
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add($"حدث خطأ أثناء حفظ التصنيفات: {ex.Message}");
        }

        return result;
    }
}
