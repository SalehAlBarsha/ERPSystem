using ERPSystem.Application.Accounting.CustomerCategories.DTOs;
using ERPSystem.Application.Common.Interfaces;
using Mapster;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.CustomerCategories.Queries;

public class GetCustomerCategoriesQuery : IRequest<List<CustomerCategoryDto>>
{
    public string? UserId { get; set; }
}

public class GetCustomerCategoriesQueryHandler : IRequestHandler<GetCustomerCategoriesQuery, List<CustomerCategoryDto>>
{
    private readonly IERPDbContext _context;

    public GetCustomerCategoriesQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<CustomerCategoryDto>> Handle(GetCustomerCategoriesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.CustomerCategories.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(c => _context.UserCustomerCategories.Any(u => u.CustomerCategoryId == c.Id && u.UserId == request.UserId));
        }

        return await query
            .ProjectToType<CustomerCategoryDto>()
            .ToListAsync(cancellationToken);
    }
}
