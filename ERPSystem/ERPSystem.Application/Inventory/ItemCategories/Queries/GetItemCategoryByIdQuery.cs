using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.ItemCategories.Queries;

public class GetItemCategoryByIdQuery : IRequest<ItemCategoryDto?>
{
    public int Id { get; set; }
}

public class GetItemCategoryByIdQueryHandler : IRequestHandler<GetItemCategoryByIdQuery, ItemCategoryDto?>
{
    private readonly IERPDbContext _context;
    public GetItemCategoryByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<ItemCategoryDto?> Handle(GetItemCategoryByIdQuery request, CancellationToken cancellationToken)
    {
        var c = await _context.ItemCategories
            .AsNoTracking()
            .Include(c => c.ParentCategory)
            .Include(c => c.SubCategories)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (c == null) return null;

        return new ItemCategoryDto
        {
            Id = c.Id,
            Code = c.Code,
            NameAr = c.NameAr,
            NameEn = c.NameEn,
            ParentCategoryId = c.ParentCategoryId,
            ParentCategoryName = c.ParentCategory?.NameAr,
            IsActive = c.IsActive,
            SubCategories = c.SubCategories?.Select(sub => new ItemCategoryDto
            {
                Id = sub.Id,
                Code = sub.Code,
                NameAr = sub.NameAr,
                NameEn = sub.NameEn,
                ParentCategoryId = sub.ParentCategoryId,
                IsActive = sub.IsActive
            }).ToList() ?? new List<ItemCategoryDto>()
        };
    }
}
