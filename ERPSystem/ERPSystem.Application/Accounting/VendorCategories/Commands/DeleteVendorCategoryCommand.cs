using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.VendorCategories.Commands;

public class DeleteVendorCategoryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteVendorCategoryCommandHandler : IRequestHandler<DeleteVendorCategoryCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteVendorCategoryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteVendorCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await _context.VendorCategories
            .Include(c => c.Vendors)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (category == null) return false;

        if (category.Vendors.Any())
        {
            throw new Exception("لا يمكن حذف التصنيف لأنه مرتبط بموردين.");
        }

        _context.VendorCategories.Remove(category);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
