using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.CustomerCategories.Commands;

public class CreateCustomerCategoryCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class CreateCustomerCategoryCommandHandler : IRequestHandler<CreateCustomerCategoryCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateCustomerCategoryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateCustomerCategoryCommand request, CancellationToken cancellationToken)
    {
        if (await _context.CustomerCategories.AnyAsync(c => c.Code == request.Code, cancellationToken))
            throw new Exception($"رمز التصنيف '{request.Code}' موجود مسبقاً.");

        var category = new CustomerCategory
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Description = request.Description,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.CustomerCategories.Add(category);
        await _context.SaveChangesAsync(cancellationToken);

        return category.Id;
    }
}
