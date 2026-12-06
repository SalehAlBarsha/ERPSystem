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

        // إضافة المكونات الجديدة مع التحقق من الكمية ومنع التبعية الدائرية
        var allComponents = await _context.ItemComponents
            .AsNoTracking()
            .Where(ic => ic.ParentItemId != request.ParentItemId)
            .Select(ic => new { ic.ParentItemId, ic.ComponentItemId })
            .ToListAsync(cancellationToken);

        var childrenMap = allComponents
            .GroupBy(x => x.ParentItemId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ComponentItemId).ToList());

        bool HasCycle(int candidateChildId)
        {
            var visited = new HashSet<int>();
            var stack = new Stack<int>();
            stack.Push(candidateChildId);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current == request.ParentItemId)
                    return true;
                if (visited.Add(current) && childrenMap.TryGetValue(current, out var nextChildren))
                {
                    foreach (var next in nextChildren)
                        stack.Push(next);
                }
            }
            return false;
        }

        foreach (var comp in request.Components)
        {
            if (comp.ComponentItemId == request.ParentItemId)
                throw new Exception("لا يمكن إضافة الصنف كمكون لنفسه.");

            if (comp.Quantity <= 0)
                throw new Exception("كمية المكون يجب أن تكون أكبر من الصفر.");

            if (HasCycle(comp.ComponentItemId))
                throw new Exception("لا يمكن إضافة مكون يؤدي إلى تبعية دائرية بين الأصناف.");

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
