using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Customers;

public class CustomerDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public int? AccountId { get; set; }
    public int? CategoryId { get; set; }
    public bool IsActive { get; set; }
}

public class GetCustomersQuery : IRequest<List<CustomerDto>> 
{ 
    public string? UserId { get; set; }
}

public class GetCustomersQueryHandler : IRequestHandler<GetCustomersQuery, List<CustomerDto>>
{
    private readonly IERPDbContext _context;
    public GetCustomersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<CustomerDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Customers.AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(c => c.CategoryId != null && _context.UserCustomerCategories.Any(uc => uc.CustomerCategoryId == c.CategoryId && uc.UserId == request.UserId));
        }

        return await query
            .OrderBy(c => c.Code)
            .Select(c => new CustomerDto
            {
                Id = c.Id, Code = c.Code, NameAr = c.NameAr, NameEn = c.NameEn,
                Phone = c.Phone, Email = c.Email, Address = c.Address, TaxNumber = c.TaxNumber,
                AccountId = c.AccountId, CategoryId = c.CategoryId, IsActive = c.IsActive
            })
            .ToListAsync(cancellationToken);
    }
}

public class CreateCustomerCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public int? AccountId { get; set; }
    public int? CategoryId { get; set; }
}

public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateCustomerCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        if (await _context.Customers.AnyAsync(c => c.Code == request.Code, cancellationToken))
            throw new Exception($"رمز العميل '{request.Code}' موجود مسبقاً.");

        var customer = new Customer
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Phone = request.Phone,
            Email = request.Email,
            Address = request.Address,
            TaxNumber = request.TaxNumber,
            AccountId = request.AccountId,
            CategoryId = request.CategoryId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.Customers.Add(customer);
        await _context.SaveChangesAsync(cancellationToken);
        return customer.Id;
    }
}
