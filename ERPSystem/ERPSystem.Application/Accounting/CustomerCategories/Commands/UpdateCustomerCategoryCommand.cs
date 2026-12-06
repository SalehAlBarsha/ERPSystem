using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.CustomerCategories.Commands;

public class UpdateCustomerCategoryCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateCustomerCategoryCommandHandler : IRequestHandler<UpdateCustomerCategoryCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateCustomerCategoryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await _context.CustomerCategories
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (category == null) return false;

        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("الرمز والاسم العربي للتصنيف مطلوبان.");

        var code = request.Code.Trim();
        if (category.Code != code && 
            await _context.CustomerCategories.AnyAsync(c => c.Code == code && c.Id != request.Id, cancellationToken))
        {
            throw new Exception($"رمز التصنيف '{code}' موجود مسبقاً.");
        }

        category.Code = code;
        category.NameAr = request.NameAr.Trim();
        category.NameEn = string.IsNullOrWhiteSpace(request.NameEn) ? category.NameEn : request.NameEn.Trim();
        category.Description = request.Description?.Trim();
        category.IsActive = request.IsActive;
        category.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
