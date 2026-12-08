using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.PriceLists.Queries;

public class GetPriceListsQuery : IRequest<List<PriceListDto>>
{
    public bool OnlyActive { get; set; } = true;
}

public class GetPriceListsQueryHandler : IRequestHandler<GetPriceListsQuery, List<PriceListDto>>
{
    private readonly IERPDbContext _context;
    public GetPriceListsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PriceListDto>> Handle(GetPriceListsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PriceLists
            .AsNoTracking()
            .Include(p => p.BasePriceList)
            .AsQueryable();

        if (request.OnlyActive)
        {
            query = query.Where(p => p.IsActive);
        }

        var lists = await query.ToListAsync(cancellationToken);

        return lists.Select(p => new PriceListDto
        {
            Id = p.Id,
            Code = p.Code,
            NameAr = p.NameAr,
            NameEn = p.NameEn,
            Type = p.Type,
            IsActive = p.IsActive,
            IsDefault = p.IsDefault,
            MarkupPercentage = p.MarkupPercentage,
            DiscountPercentage = p.DiscountPercentage,
            BasePriceListId = p.BasePriceListId,
            BasePriceListName = p.BasePriceList?.NameAr,
            ValidFrom = p.ValidFrom,
            ValidTo = p.ValidTo
        }).ToList();
    }
}

public class GetPriceListByIdQuery : IRequest<PriceListDto?>
{
    public int Id { get; set; }
}

public class GetPriceListByIdQueryHandler : IRequestHandler<GetPriceListByIdQuery, PriceListDto?>
{
    private readonly IERPDbContext _context;
    public GetPriceListByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PriceListDto?> Handle(GetPriceListByIdQuery request, CancellationToken cancellationToken)
    {
        var p = await _context.PriceLists
            .AsNoTracking()
            .Include(x => x.BasePriceList)
            .Include(x => x.Items).ThenInclude(i => i.Item)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        if (p == null) return null;

        return new PriceListDto
        {
            Id = p.Id,
            Code = p.Code,
            NameAr = p.NameAr,
            NameEn = p.NameEn,
            Type = p.Type,
            IsActive = p.IsActive,
            IsDefault = p.IsDefault,
            MarkupPercentage = p.MarkupPercentage,
            DiscountPercentage = p.DiscountPercentage,
            BasePriceListId = p.BasePriceListId,
            BasePriceListName = p.BasePriceList?.NameAr,
            ValidFrom = p.ValidFrom,
            ValidTo = p.ValidTo,
            Items = p.Items.Select(item => new PriceListItemDto
            {
                Id = item.Id,
                PriceListId = item.PriceListId,
                ItemId = item.ItemId,
                ItemCode = item.Item?.ItemCode ?? string.Empty,
                ItemNameAr = item.Item?.NameAr ?? string.Empty,
                ItemNameEn = item.Item?.NameEn,
                Barcode = item.Item?.Barcode,
                UnitPrice = item.UnitPrice,
                MinQuantity = item.MinQuantity,
                MaxDiscount = item.MaxDiscount
            }).ToList()
        };
    }
}
