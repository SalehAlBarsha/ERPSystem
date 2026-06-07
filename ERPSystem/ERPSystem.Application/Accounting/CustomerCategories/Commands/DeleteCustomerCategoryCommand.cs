using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.CustomerCategories.Commands;

public class DeleteCustomerCategoryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteCustomerCategoryCommandHandler : IRequestHandler<DeleteCustomerCategoryCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteCustomerCategoryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await _context.CustomerCategories
            .Include(c => c.Customers)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (category == null) return false;

        if (category.Customers.Any())
        {
            throw new Exception("لا يمكن حذف التصنيف لأنه مرتبط بعملاء.");
        }

        _context.CustomerCategories.Remove(category);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
