using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.VendorCategories.Commands;

public class UpdateVendorCategoryCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateVendorCategoryCommandHandler : IRequestHandler<UpdateVendorCategoryCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateVendorCategoryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateVendorCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await _context.VendorCategories
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (category == null) return false;

        if (category.Code != request.Code && 
            await _context.VendorCategories.AnyAsync(c => c.Code == request.Code && c.Id != request.Id, cancellationToken))
        {
            throw new Exception($"رمز التصنيف '{request.Code}' موجود مسبقاً.");
        }

        category.Code = request.Code;
        category.NameAr = request.NameAr;
        category.NameEn = request.NameEn;
        category.Description = request.Description;
        category.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
