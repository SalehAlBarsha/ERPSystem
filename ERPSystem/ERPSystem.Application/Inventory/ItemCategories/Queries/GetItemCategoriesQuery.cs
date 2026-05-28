using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.ItemCategories.Queries;

public class GetItemCategoriesQuery : IRequest<List<ItemCategoryDto>> { }

public class GetItemCategoriesQueryHandler : IRequestHandler<GetItemCategoriesQuery, List<ItemCategoryDto>>
{
    private readonly IERPDbContext _context;
    public GetItemCategoriesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ItemCategoryDto>> Handle(GetItemCategoriesQuery request, CancellationToken cancellationToken)
    {
        var all = await _context.ItemCategories
            .AsNoTracking()
            .OrderBy(c => c.Code)
            .ToListAsync(cancellationToken);

        var lookup = all.ToLookup(c => c.ParentCategoryId);

        List<ItemCategoryDto> BuildTree(int? parentId)
        {
            return lookup[parentId].Select(c => new ItemCategoryDto
            {
                Id = c.Id,
                Code = c.Code,
                NameAr = c.NameAr,
                NameEn = c.NameEn,
                ParentCategoryId = c.ParentCategoryId,
                ParentCategoryName = c.ParentCategoryId.HasValue ? all.FirstOrDefault(p => p.Id == c.ParentCategoryId)?.NameAr : null,
                IsActive = c.IsActive,
                SubCategories = BuildTree(c.Id)
            }).ToList();
        }

        return BuildTree(null);
    }
}
