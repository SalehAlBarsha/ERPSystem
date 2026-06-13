using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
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

namespace ERPSystem.Application.Inventory.PriceLists.Commands;

public class ImportPriceListComponentsBulkCommand : IRequest<ExcelImportResult>
{
    public int PriceListId { get; set; }
    public List<ParsedPriceListComponentDto> Components { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportPriceListComponentsBulkCommandHandler : IRequestHandler<ImportPriceListComponentsBulkCommand, ExcelImportResult>
{
    private readonly PriceListComponentsExcelImportService _importService;

    public ImportPriceListComponentsBulkCommandHandler(PriceListComponentsExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportPriceListComponentsBulkCommand request, CancellationToken cancellationToken)
    {
        _importService.PriceListId = request.PriceListId;
        return await _importService.ImportAsync(
            request.Components,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class PriceListComponentsExcelImportService : ExcelImportServiceBase<ParsedPriceListComponentDto>
{
    public int PriceListId { get; set; }
    private Dictionary<int, PriceListItem> _priceListItemsByItemId = new();
    private readonly HashSet<int> _clearedParentItemIds = new();

    protected override string ModuleName => "PriceListComponents";

    public PriceListComponentsExcelImportService(IERPDbContext context, ILogger<PriceListComponentsExcelImportService> logger) 
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedPriceListComponentDto> validItems, CancellationToken cancellationToken)
    {
        _clearedParentItemIds.Clear();

        var parentIds = validItems.Select(x => x.ParentItemId).Distinct().ToList();

        var listItems = await _context.PriceListItems
            .Include(pi => pi.Components)
            .Where(pi => pi.PriceListId == PriceListId && parentIds.Contains(pi.ItemId))
            .ToListAsync(cancellationToken);

        _priceListItemsByItemId = listItems.ToDictionary(pi => pi.ItemId, pi => pi);
    }

    protected override async Task<bool?> ProcessItemAsync(ParsedPriceListComponentDto dto, CancellationToken cancellationToken)
    {
        // 1. Get or create PriceListItem
        if (!_priceListItemsByItemId.TryGetValue(dto.ParentItemId, out var priceListItem))
        {
            priceListItem = new PriceListItem
            {
                PriceListId = PriceListId,
                ItemId = dto.ParentItemId,
                UnitPrice = 0m,
                CreatedAt = DateTime.UtcNow
            };
            _context.PriceListItems.Add(priceListItem);
            // Save immediately to generate ID for components
            await _context.SaveChangesAsync(cancellationToken);
            _priceListItemsByItemId.Add(dto.ParentItemId, priceListItem);
        }

        // 2. Clear old components if not cleared already in this run
        if (!_clearedParentItemIds.Contains(dto.ParentItemId))
        {
            if (priceListItem.Components != null && priceListItem.Components.Any())
            {
                _context.PriceListItemComponents.RemoveRange(priceListItem.Components);
                priceListItem.Components.Clear();
            }
            _clearedParentItemIds.Add(dto.ParentItemId);
        }

        // 3. Add new component
        var newComp = new PriceListItemComponent
        {
            PriceListItemId = priceListItem.Id,
            ComponentItemId = dto.ComponentItemId,
            Quantity = dto.Quantity,
            CreatedAt = DateTime.UtcNow
        };
        _context.PriceListItemComponents.Add(newComp);
        priceListItem.Components ??= new List<PriceListItemComponent>();
        priceListItem.Components.Add(newComp);

        return false; // mark as added
    }

    protected override string GetItemDisplayKey(ParsedPriceListComponentDto dto) => 
        $"{dto.ParentItemCode} -> {dto.ComponentItemCode}";
}
