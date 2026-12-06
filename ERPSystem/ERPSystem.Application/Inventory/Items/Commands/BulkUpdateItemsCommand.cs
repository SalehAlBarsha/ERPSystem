using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.Items.Commands;

public class BulkUpdateItemsCommand : IRequest<bool>
{
    public List<int> Ids { get; set; } = new();

    public bool UpdateCategoryId { get; set; }
    public int? CategoryId { get; set; }

    public bool UpdateItemType { get; set; }
    public ItemType ItemType { get; set; }

    public bool UpdatePrimaryUOMId { get; set; }
    public int PrimaryUOMId { get; set; }

    public bool UpdateSecondaryUOMId { get; set; }
    public int? SecondaryUOMId { get; set; }

    public bool UpdateTrackInventory { get; set; }
    public bool TrackInventory { get; set; }

    public bool UpdateIsBatchTracked { get; set; }
    public bool IsBatchTracked { get; set; }

    public bool UpdateIsSerialTracked { get; set; }
    public bool IsSerialTracked { get; set; }

    public bool UpdateIsActive { get; set; }
    public bool IsActive { get; set; }
}

public class BulkUpdateItemsCommandHandler : IRequestHandler<BulkUpdateItemsCommand, bool>
{
    private readonly IERPDbContext _context;

    public BulkUpdateItemsCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(BulkUpdateItemsCommand request, CancellationToken cancellationToken)
    {
        if (request.Ids == null || !request.Ids.Any())
            throw new Exception("يجب تحديد صنف واحد على الأقل للتحديث.");

        if (request.UpdateIsBatchTracked && request.UpdateIsSerialTracked && request.IsBatchTracked && request.IsSerialTracked)
            throw new Exception("لا يمكن تفعيل تتبع الدفعات وتتبع الأرقام التسلسلية معاً لنفس الأصناف.");

        var items = await _context.Items
            .Where(i => request.Ids.Contains(i.Id))
            .ToListAsync(cancellationToken);

        var itemsWithHistory = new HashSet<int>();
        if (request.UpdatePrimaryUOMId || request.UpdateTrackInventory || request.UpdateIsBatchTracked || request.UpdateIsSerialTracked)
        {
            var movedIds = await _context.InventoryMovementLines
                .Where(l => request.Ids.Contains(l.ItemId))
                .Select(l => l.ItemId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var balancedIds = await _context.ItemWarehouseBalances
                .Where(b => request.Ids.Contains(b.ItemId) && (b.Quantity != 0 || b.ReservedQuantity != 0))
                .Select(b => b.ItemId)
                .Distinct()
                .ToListAsync(cancellationToken);

            itemsWithHistory = movedIds.Union(balancedIds).ToHashSet();
        }

        foreach (var item in items)
        {
            if (itemsWithHistory.Contains(item.Id))
            {
                if (request.UpdatePrimaryUOMId && item.PrimaryUOMId != request.PrimaryUOMId)
                    throw new Exception($"لا يمكن تغيير وحدة القياس الأساسية للصنف {item.NameAr} لوجود حركات أو أرصدة.");
                if ((request.UpdateTrackInventory && item.TrackInventory != request.TrackInventory) ||
                    (request.UpdateIsBatchTracked && item.IsBatchTracked != request.IsBatchTracked) ||
                    (request.UpdateIsSerialTracked && item.IsSerialTracked != request.IsSerialTracked))
                    throw new Exception($"لا يمكن تغيير إعدادات التتبع للصنف {item.NameAr} لوجود حركات أو أرصدة.");
            }

            if (request.UpdateCategoryId)
                item.CategoryId = request.CategoryId;

            if (request.UpdateItemType)
                item.ItemType = request.ItemType;

            if (request.UpdatePrimaryUOMId)
                item.PrimaryUOMId = request.PrimaryUOMId;

            if (request.UpdateSecondaryUOMId)
                item.SecondaryUOMId = request.SecondaryUOMId;

            if (request.UpdateTrackInventory)
                item.TrackInventory = request.TrackInventory;

            if (request.UpdateIsBatchTracked)
                item.IsBatchTracked = request.IsBatchTracked;

            if (request.UpdateIsSerialTracked)
                item.IsSerialTracked = request.IsSerialTracked;

            if (item.IsBatchTracked && item.IsSerialTracked)
                throw new Exception($"لا يمكن تفعيل تتبع الدفعات وتتبع السيريال معاً للصنف {item.NameAr}.");

            if (request.UpdateIsActive)
                item.IsActive = request.IsActive;

            item.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
