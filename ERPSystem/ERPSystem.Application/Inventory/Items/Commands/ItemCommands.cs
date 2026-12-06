using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.Items.Commands;

public class CreateItemCommand : IRequest<int>
{
    public string ItemCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Barcode { get; set; }
    public ItemType ItemType { get; set; }
    public int? CategoryId { get; set; }
    public int PrimaryUOMId { get; set; }
    public int? SecondaryUOMId { get; set; }
    public decimal ConversionFactor { get; set; } = 1;
    public decimal MinStock { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public decimal MaxStock { get; set; }
    public CostingMethod CostingMethod { get; set; } = CostingMethod.WeightedAverage;
    public bool TrackInventory { get; set; } = true;
    public bool IsBatchTracked { get; set; }
    public bool IsSerialTracked { get; set; }
    public List<ItemBarcodeDto> Barcodes { get; set; } = new();
}

public class CreateItemCommandHandler : IRequestHandler<CreateItemCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateItemCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateItemCommand request, CancellationToken cancellationToken)
    {
        if (await _context.Items.AnyAsync(i => i.ItemCode == request.ItemCode, cancellationToken))
            throw new Exception("كود الصنف موجود مسبقاً.");

        if (!string.IsNullOrEmpty(request.Barcode) && await _context.Items.AnyAsync(i => i.Barcode == request.Barcode, cancellationToken))
            throw new Exception("الباركود موجود مسبقاً.");

        if (request.IsBatchTracked && request.IsSerialTracked)
            throw new Exception("لا يمكن تفعيل تتبع الدفعات وتتبع الأرقام التسلسلية معاً لنفس الصنف.");

        if (request.ConversionFactor <= 0)
            throw new Exception("معامل التحويل يجب أن يكون أكبر من الصفر.");

        var entity = new Item
        {
            ItemCode = request.ItemCode,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Description = request.Description,
            Barcode = request.Barcode,
            ItemType = request.ItemType,
            CategoryId = request.CategoryId,
            PrimaryUOMId = request.PrimaryUOMId,
            SecondaryUOMId = request.SecondaryUOMId,
            ConversionFactor = request.ConversionFactor,
            MinStock = request.MinStock,
            ReorderPoint = request.ReorderPoint,
            ReorderQuantity = request.ReorderQuantity,
            MaxStock = request.MaxStock,
            CostingMethod = request.CostingMethod,
            TrackInventory = request.TrackInventory,
            IsBatchTracked = request.IsBatchTracked,
            IsSerialTracked = request.IsSerialTracked,
            CreatedAt = DateTime.UtcNow
        };

        if (request.Barcodes != null)
        {
            var barcodeStrings = request.Barcodes.Where(b => !string.IsNullOrWhiteSpace(b.Barcode)).Select(b => b.Barcode.Trim()).ToList();
            if (barcodeStrings.Count != barcodeStrings.Distinct().Count())
                throw new Exception("توجد باركودات متكررة في القائمة المدخلة.");

            foreach (var b in request.Barcodes)
            {
                if (!string.IsNullOrWhiteSpace(b.Barcode))
                {
                    var barcodeTrimmed = b.Barcode.Trim();
                    if (await _context.ItemBarcodes.AnyAsync(bc => bc.Barcode == barcodeTrimmed, cancellationToken) || 
                        await _context.Items.AnyAsync(i => i.Barcode == barcodeTrimmed, cancellationToken) ||
                        barcodeTrimmed == request.Barcode)
                    {
                        throw new Exception($"الباركود {barcodeTrimmed} موجود مسبقاً.");
                    }

                    entity.Barcodes.Add(new ItemBarcode
                    {
                        Barcode = barcodeTrimmed,
                        UnitOfMeasureId = b.UnitOfMeasureId,
                        Description = b.Description
                    });
                }
            }
        }

        _context.Items.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdateItemCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Barcode { get; set; }
    public ItemType ItemType { get; set; }
    public int? CategoryId { get; set; }
    public int PrimaryUOMId { get; set; }
    public int? SecondaryUOMId { get; set; }
    public decimal ConversionFactor { get; set; } = 1;
    public decimal MinStock { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public decimal MaxStock { get; set; }
    public CostingMethod CostingMethod { get; set; } = CostingMethod.WeightedAverage;
    public bool IsActive { get; set; }
    public bool TrackInventory { get; set; }
    public bool IsBatchTracked { get; set; }
    public bool IsSerialTracked { get; set; }
    public List<ItemBarcodeDto> Barcodes { get; set; } = new();
}

public class UpdateItemCommandHandler : IRequestHandler<UpdateItemCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateItemCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateItemCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.Items.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("الصنف غير موجود.");

        if (await _context.Items.AnyAsync(i => i.ItemCode == request.ItemCode && i.Id != request.Id, cancellationToken))
            throw new Exception("كود الصنف موجود مسبقاً.");

        if (!string.IsNullOrEmpty(request.Barcode) && await _context.Items.AnyAsync(i => i.Barcode == request.Barcode && i.Id != request.Id, cancellationToken))
            throw new Exception("الباركود موجود مسبقاً.");

        if (request.IsBatchTracked && request.IsSerialTracked)
            throw new Exception("لا يمكن تفعيل تتبع الدفعات وتتبع الأرقام التسلسلية معاً لنفس الصنف.");

        if (request.ConversionFactor <= 0)
            throw new Exception("معامل التحويل يجب أن يكون أكبر من الصفر.");

        bool hasInventoryHistory = await _context.InventoryMovementLines.AnyAsync(l => l.ItemId == request.Id, cancellationToken)
            || await _context.ItemWarehouseBalances.AnyAsync(b => b.ItemId == request.Id && (b.Quantity != 0 || b.ReservedQuantity != 0), cancellationToken);

        if (hasInventoryHistory)
        {
            if (entity.PrimaryUOMId != request.PrimaryUOMId)
                throw new Exception("لا يمكن تغيير وحدة القياس الأساسية لصنف له حركات أو أرصدة مخزنية.");
            if (entity.IsBatchTracked != request.IsBatchTracked || entity.IsSerialTracked != request.IsSerialTracked || entity.TrackInventory != request.TrackInventory)
                throw new Exception("لا يمكن تغيير إعدادات التتبع (المخزون / الدفعات / السيريال) لصنف له حركات أو أرصدة مخزنية.");
        }

        entity.ItemCode = request.ItemCode;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.Description = request.Description;
        entity.Barcode = request.Barcode;
        entity.ItemType = request.ItemType;
        entity.CategoryId = request.CategoryId;
        entity.PrimaryUOMId = request.PrimaryUOMId;
        entity.SecondaryUOMId = request.SecondaryUOMId;
        entity.ConversionFactor = request.ConversionFactor;
        entity.MinStock = request.MinStock;
        entity.ReorderPoint = request.ReorderPoint;
        entity.ReorderQuantity = request.ReorderQuantity;
        entity.MaxStock = request.MaxStock;
        entity.CostingMethod = request.CostingMethod;
        entity.IsActive = request.IsActive;
        entity.TrackInventory = request.TrackInventory;
        entity.IsBatchTracked = request.IsBatchTracked;
        entity.IsSerialTracked = request.IsSerialTracked;
        entity.UpdatedAt = DateTime.UtcNow;

        // Update barcodes
        // 1. Remove old ones
        var existingBarcodes = await _context.ItemBarcodes.Where(b => b.ItemId == entity.Id).ToListAsync(cancellationToken);
        _context.ItemBarcodes.RemoveRange(existingBarcodes);

        // 2. Add new ones
        if (request.Barcodes != null)
        {
            var barcodeStrings = request.Barcodes.Where(b => !string.IsNullOrWhiteSpace(b.Barcode)).Select(b => b.Barcode.Trim()).ToList();
            if (barcodeStrings.Count != barcodeStrings.Distinct().Count())
                throw new Exception("توجد باركودات متكررة في القائمة المدخلة.");

            foreach (var b in request.Barcodes)
            {
                if (!string.IsNullOrWhiteSpace(b.Barcode))
                {
                    var barcodeTrimmed = b.Barcode.Trim();
                    if (await _context.ItemBarcodes.AnyAsync(bc => bc.Barcode == barcodeTrimmed && bc.ItemId != entity.Id, cancellationToken) ||
                        await _context.Items.AnyAsync(i => i.Barcode == barcodeTrimmed && i.Id != entity.Id, cancellationToken) ||
                        barcodeTrimmed == request.Barcode)
                    {
                        throw new Exception($"الباركود {barcodeTrimmed} موجود مسبقاً.");
                    }

                    entity.Barcodes.Add(new ItemBarcode
                    {
                        Barcode = barcodeTrimmed,
                        UnitOfMeasureId = b.UnitOfMeasureId,
                        Description = b.Description
                    });
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteItemCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteItemCommandHandler : IRequestHandler<DeleteItemCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteItemCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteItemCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.Items.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("الصنف غير موجود.");

        if (await _context.InventoryMovementLines.AnyAsync(l => l.ItemId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف صنف مرتبط بحركات مخزنية.");

        if (await _context.ItemWarehouseBalances.AnyAsync(b => b.ItemId == request.Id && (b.Quantity != 0 || b.ReservedQuantity != 0), cancellationToken))
            throw new Exception("لا يمكن حذف صنف يحتوي على أرصدة أو كميات محجوزة.");

        if (await _context.PhysicalCountLines.AnyAsync(l => l.ItemId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف صنف مرتبط بجلسات جرد فعلي.");

        if (await _context.PurchaseOrderLines.AnyAsync(l => l.ItemId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف صنف مرتبط بأوامر شراء.");

        if (await _context.SalesInvoiceLines.AnyAsync(l => l.ItemId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف صنف مرتبط بفواتير مبيعات.");

        if (await _context.PosOrderLines.AnyAsync(l => l.ItemId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف صنف مرتبط بفواتير نقاط البيع.");

        if (await _context.ItemComponents.AnyAsync(c => c.ParentItemId == request.Id || c.ComponentItemId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف صنف مرتبط كمكون أو صنف مجمع.");

        if (await _context.PriceListItems.AnyAsync(p => p.ItemId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف صنف مرتبط بقوائم الأسعار.");

        _context.Items.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class ToggleBatchFreezeCommand : IRequest<bool>
{
    public int BatchId { get; set; }
}

public class ToggleBatchFreezeCommandHandler : IRequestHandler<ToggleBatchFreezeCommand, bool>
{
    private readonly IERPDbContext _context;
    public ToggleBatchFreezeCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ToggleBatchFreezeCommand request, CancellationToken cancellationToken)
    {
        var batch = await _context.ItemBatches.FindAsync(new object[] { request.BatchId }, cancellationToken)
            ?? throw new Exception("الدفعة غير موجودة.");

        batch.IsFrozen = !batch.IsFrozen;
        await _context.SaveChangesAsync(cancellationToken);
        return batch.IsFrozen;
    }
}

public class UpdateSerialWarrantyCommand : IRequest<bool>
{
    public int SerialId { get; set; }
    public DateTime? WarrantyExpirationDate { get; set; }
}

public class UpdateSerialWarrantyCommandHandler : IRequestHandler<UpdateSerialWarrantyCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSerialWarrantyCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSerialWarrantyCommand request, CancellationToken cancellationToken)
    {
        var serial = await _context.ItemSerials.FindAsync(new object[] { request.SerialId }, cancellationToken)
            ?? throw new Exception("الرقم التسلسلي غير موجود.");

        serial.WarrantyExpirationDate = request.WarrantyExpirationDate;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

