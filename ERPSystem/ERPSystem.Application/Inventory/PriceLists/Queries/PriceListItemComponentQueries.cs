using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.PriceLists.Queries;

public class GetPriceListItemComponentsQuery : IRequest<List<PriceListItemComponentDto>>
{
    public int PriceListId { get; set; }
    public int ItemId { get; set; }
}

public class PriceListItemComponentDto
{
    public int Id { get; set; }
    public int ComponentItemId { get; set; }
    public string ComponentItemCode { get; set; } = string.Empty;
    public string ComponentItemNameAr { get; set; } = string.Empty;
    public string ComponentItemPrimaryUomName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
}

public class GetPriceListItemComponentsQueryHandler : IRequestHandler<GetPriceListItemComponentsQuery, List<PriceListItemComponentDto>>
{
    private readonly IERPDbContext _context;
    public GetPriceListItemComponentsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PriceListItemComponentDto>> Handle(GetPriceListItemComponentsQuery request, CancellationToken cancellationToken)
    {
        var priceListItem = await _context.PriceListItems
            .AsNoTracking()
            .FirstOrDefaultAsync(pi => pi.PriceListId == request.PriceListId && pi.ItemId == request.ItemId, cancellationToken);

        if (priceListItem == null)
            return new List<PriceListItemComponentDto>();

        return await _context.PriceListItemComponents
            .AsNoTracking()
            .Where(c => c.PriceListItemId == priceListItem.Id)
            .Include(c => c.ComponentItem)
                .ThenInclude(ci => ci.PrimaryUOM)
            .Select(c => new PriceListItemComponentDto
            {
                Id = c.Id,
                ComponentItemId = c.ComponentItemId,
                ComponentItemCode = c.ComponentItem.ItemCode,
                ComponentItemNameAr = c.ComponentItem.NameAr,
                ComponentItemPrimaryUomName = c.ComponentItem.PrimaryUOM.NameAr,
                Quantity = c.Quantity
            })
            .ToListAsync(cancellationToken);
    }
}
