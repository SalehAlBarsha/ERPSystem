using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.VendorCategories.Commands;

public class CreateVendorCategoryCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class CreateVendorCategoryCommandHandler : IRequestHandler<CreateVendorCategoryCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateVendorCategoryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateVendorCategoryCommand request, CancellationToken cancellationToken)
    {
        if (await _context.VendorCategories.AnyAsync(v => v.Code == request.Code, cancellationToken))
            throw new Exception($"رمز التصنيف '{request.Code}' موجود مسبقاً.");

        var category = new VendorCategory
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Description = request.Description,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.VendorCategories.Add(category);
        await _context.SaveChangesAsync(cancellationToken);

        return category.Id;
    }
}
