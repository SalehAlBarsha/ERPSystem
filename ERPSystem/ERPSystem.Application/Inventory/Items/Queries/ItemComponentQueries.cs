using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.Items.Queries;

public class GetItemComponentsQuery : IRequest<List<ItemComponentDto>>
{
    public int ParentItemId { get; set; }
}

public class ItemComponentDto
{
    public int Id { get; set; }
    public int ComponentItemId { get; set; }
    public string ComponentItemCode { get; set; } = string.Empty;
    public string ComponentItemNameAr { get; set; } = string.Empty;
    public string ComponentItemPrimaryUomName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
}

public class GetItemComponentsQueryHandler : IRequestHandler<GetItemComponentsQuery, List<ItemComponentDto>>
{
    private readonly IERPDbContext _context;
    public GetItemComponentsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ItemComponentDto>> Handle(GetItemComponentsQuery request, CancellationToken cancellationToken)
    {
        return await _context.ItemComponents
            .AsNoTracking()
            .Where(ic => ic.ParentItemId == request.ParentItemId)
            .Include(ic => ic.ComponentItem)
                .ThenInclude(ci => ci.PrimaryUOM)
            .Select(ic => new ItemComponentDto
            {
                Id = ic.Id,
                ComponentItemId = ic.ComponentItemId,
                ComponentItemCode = ic.ComponentItem.ItemCode,
                ComponentItemNameAr = ic.ComponentItem.NameAr,
                ComponentItemPrimaryUomName = ic.ComponentItem.PrimaryUOM.NameAr,
                Quantity = ic.Quantity
            })
            .ToListAsync(cancellationToken);
    }
}
