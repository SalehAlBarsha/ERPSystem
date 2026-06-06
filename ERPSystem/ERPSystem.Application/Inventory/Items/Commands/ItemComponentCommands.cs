using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.Items.Commands;

public class SaveItemComponentsCommand : IRequest<bool>
{
    public int ParentItemId { get; set; }
    public List<ItemComponentInputDto> Components { get; set; } = new();
}

public class ItemComponentInputDto
{
    public int ComponentItemId { get; set; }
    public decimal Quantity { get; set; }
}

public class SaveItemComponentsCommandHandler : IRequestHandler<SaveItemComponentsCommand, bool>
{
    private readonly IERPDbContext _context;
    public SaveItemComponentsCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(SaveItemComponentsCommand request, CancellationToken cancellationToken)
    {
        var parent = await _context.Items.FindAsync(new object[] { request.ParentItemId }, cancellationToken)
            ?? throw new Exception("الصنف الأب غير موجود.");

        // مسح المكونات القديمة المرتبطة بهذا الصنف
        var existing = await _context.ItemComponents
            .Where(ic => ic.ParentItemId == request.ParentItemId)
            .ToListAsync(cancellationToken);
        _context.ItemComponents.RemoveRange(existing);

        // إضافة المكونات الجديدة
        foreach (var comp in request.Components)
        {
            if (comp.ComponentItemId == request.ParentItemId)
                throw new Exception("لا يمكن إضافة الصنف كمكون لنفسه.");

            _context.ItemComponents.Add(new ItemComponent
            {
                ParentItemId = request.ParentItemId,
                ComponentItemId = comp.ComponentItemId,
                Quantity = comp.Quantity,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
