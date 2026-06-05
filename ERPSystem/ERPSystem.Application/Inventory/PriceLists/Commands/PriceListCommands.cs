using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.PriceLists.Commands;

public class CreatePriceListCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PriceListType Type { get; set; }
    public bool IsDefault { get; set; }
    public decimal? MarkupPercentage { get; set; }
    public decimal? DiscountPercentage { get; set; }
    public int? BasePriceListId { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
}

public class CreatePriceListCommandHandler : IRequestHandler<CreatePriceListCommand, int>
{
    private readonly IERPDbContext _context;
    public CreatePriceListCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreatePriceListCommand request, CancellationToken cancellationToken)
    {
        if (await _context.PriceLists.AnyAsync(p => p.Code == request.Code, cancellationToken))
            throw new Exception("كود قائمة الأسعار موجود مسبقاً.");

        if (request.IsDefault)
        {
            // Reset existing defaults
            var defaults = await _context.PriceLists.Where(p => p.IsDefault).ToListAsync(cancellationToken);
            foreach (var d in defaults) d.IsDefault = false;
        }

        var entity = new PriceList
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Type = request.Type,
            IsDefault = request.IsDefault,
            IsActive = true,
            MarkupPercentage = request.MarkupPercentage,
            DiscountPercentage = request.DiscountPercentage,
            BasePriceListId = request.BasePriceListId,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
            CreatedAt = DateTime.UtcNow
        };

        _context.PriceLists.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdatePriceListCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }
    public decimal? MarkupPercentage { get; set; }
    public decimal? DiscountPercentage { get; set; }
    public int? BasePriceListId { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
}

public class UpdatePriceListCommandHandler : IRequestHandler<UpdatePriceListCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePriceListCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePriceListCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.PriceLists.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        if (await _context.PriceLists.AnyAsync(p => p.Code == request.Code && p.Id != request.Id, cancellationToken))
            throw new Exception("كود قائمة الأسعار موجود مسبقاً.");

        if (request.IsDefault && !entity.IsDefault)
        {
            var defaults = await _context.PriceLists.Where(p => p.IsDefault && p.Id != request.Id).ToListAsync(cancellationToken);
            foreach (var d in defaults) d.IsDefault = false;
        }

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.IsActive = request.IsActive;
        entity.IsDefault = request.IsDefault;
        entity.MarkupPercentage = request.MarkupPercentage;
        entity.DiscountPercentage = request.DiscountPercentage;
        entity.BasePriceListId = request.BasePriceListId;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class SetPriceListItemsCommand : IRequest<bool>
{
    public int PriceListId { get; set; }
    public List<PriceListItemDto> Items { get; set; } = new();
}

public class SetPriceListItemsCommandHandler : IRequestHandler<SetPriceListItemsCommand, bool>
{
    private readonly IERPDbContext _context;
    public SetPriceListItemsCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(SetPriceListItemsCommand request, CancellationToken cancellationToken)
    {
        var priceList = await _context.PriceLists.Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == request.PriceListId, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        // Remove existing items
        _context.PriceListItems.RemoveRange(priceList.Items);

        // Add new items
        foreach (var item in request.Items)
        {
            priceList.Items.Add(new PriceListItem
            {
                ItemId = item.ItemId,
                UnitPrice = item.UnitPrice,
                MinQuantity = item.MinQuantity,
                MaxDiscount = item.MaxDiscount,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeletePriceListCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeletePriceListCommandHandler : IRequestHandler<DeletePriceListCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeletePriceListCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeletePriceListCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.PriceLists.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        if (entity.IsDefault)
            throw new Exception("لا يمكن حذف قائمة الأسعار الافتراضية للنظام.");

        if (await _context.PosConfigs.AnyAsync(c => c.DefaultPriceListId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف قائمة الأسعار لأنها مربوطة بنقاط بيع مفعلة.");

        _context.PriceLists.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
