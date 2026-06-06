using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.Items.Commands;

public class BulkRestoreItemsCommand : IRequest<bool>
{
    public List<int> Ids { get; set; } = new();
}

public class BulkRestoreItemsCommandHandler : IRequestHandler<BulkRestoreItemsCommand, bool>
{
    private readonly IERPDbContext _context;

    public BulkRestoreItemsCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(BulkRestoreItemsCommand request, CancellationToken cancellationToken)
    {
        if (request.Ids == null || !request.Ids.Any())
            throw new Exception("يجب تحديد صنف واحد على الأقل.");

        var items = await _context.Items
            .Where(i => request.Ids.Contains(i.Id))
            .ToListAsync(cancellationToken);

        foreach (var item in items)
        {
            item.IsActive = true;
            item.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
