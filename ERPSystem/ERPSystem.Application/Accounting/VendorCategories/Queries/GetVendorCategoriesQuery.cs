using ERPSystem.Application.Accounting.VendorCategories.DTOs;
using ERPSystem.Application.Common.Interfaces;
using Mapster;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.VendorCategories.Queries;

public class GetVendorCategoriesQuery : IRequest<List<VendorCategoryDto>>
{
    public string? UserId { get; set; }
}

public class GetVendorCategoriesQueryHandler : IRequestHandler<GetVendorCategoriesQuery, List<VendorCategoryDto>>
{
    private readonly IERPDbContext _context;

    public GetVendorCategoriesQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<VendorCategoryDto>> Handle(GetVendorCategoriesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.VendorCategories.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(c => _context.UserVendorCategories.Any(u => u.VendorCategoryId == c.Id && u.UserId == request.UserId));
        }

        return await query
            .ProjectToType<VendorCategoryDto>()
            .ToListAsync(cancellationToken);
    }
}
