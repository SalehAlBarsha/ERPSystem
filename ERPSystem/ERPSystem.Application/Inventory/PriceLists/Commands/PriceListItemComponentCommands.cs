using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.PriceLists.Commands;

public class SavePriceListItemComponentsCommand : IRequest<bool>
{
    public int PriceListId { get; set; }
    public int ItemId { get; set; }
    public List<PriceListItemComponentInputDto> Components { get; set; } = new();
}

public class PriceListItemComponentInputDto
{
    public int ComponentItemId { get; set; }
    public decimal Quantity { get; set; }
}

public class SavePriceListItemComponentsCommandHandler : IRequestHandler<SavePriceListItemComponentsCommand, bool>
{
    private readonly IERPDbContext _context;
    public SavePriceListItemComponentsCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(SavePriceListItemComponentsCommand request, CancellationToken cancellationToken)
    {
        // البحث عن بند قائمة الأسعار أو إنشائه إن لم يكن موجوداً بسعر 0 مؤقتاً
        var priceListItem = await _context.PriceListItems
            .FirstOrDefaultAsync(pi => pi.PriceListId == request.PriceListId && pi.ItemId == request.ItemId, cancellationToken);

        if (priceListItem == null)
        {
            priceListItem = new PriceListItem
            {
                PriceListId = request.PriceListId,
                ItemId = request.ItemId,
                UnitPrice = 0m, // سعر افتراضي
                CreatedAt = DateTime.UtcNow
            };
            _context.PriceListItems.Add(priceListItem);
            await _context.SaveChangesAsync(cancellationToken);
        }

        // مسح المكونات القديمة لهذا البند
        var existing = await _context.PriceListItemComponents
            .Where(c => c.PriceListItemId == priceListItem.Id)
            .ToListAsync(cancellationToken);
        _context.PriceListItemComponents.RemoveRange(existing);

        // إضافة المكونات الجديدة
        foreach (var comp in request.Components)
        {
            if (comp.ComponentItemId == request.ItemId)
                throw new Exception("لا يمكن إضافة الصنف كمكون لنفسه.");

            _context.PriceListItemComponents.Add(new PriceListItemComponent
            {
                PriceListItemId = priceListItem.Id,
                ComponentItemId = comp.ComponentItemId,
                Quantity = comp.Quantity,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
