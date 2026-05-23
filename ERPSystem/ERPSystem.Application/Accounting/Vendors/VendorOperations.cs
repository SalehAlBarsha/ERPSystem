using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vendors;

public class VendorDto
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

public class GetVendorsQuery : IRequest<List<VendorDto>> 
{ 
    public string? UserId { get; set; }
}

public class GetVendorsQueryHandler : IRequestHandler<GetVendorsQuery, List<VendorDto>>
{
    private readonly IERPDbContext _context;
    public GetVendorsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<VendorDto>> Handle(GetVendorsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Vendors.AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(v => v.CategoryId != null && _context.UserVendorCategories.Any(uv => uv.VendorCategoryId == v.CategoryId && uv.UserId == request.UserId));
        }

        return await query
            .OrderBy(v => v.Code)
            .Select(v => new VendorDto
            {
                Id = v.Id, Code = v.Code, NameAr = v.NameAr, NameEn = v.NameEn,
                Phone = v.Phone, Email = v.Email, Address = v.Address, TaxNumber = v.TaxNumber,
                AccountId = v.AccountId, CategoryId = v.CategoryId, IsActive = v.IsActive
            })
            .ToListAsync(cancellationToken);
    }
}

public class CreateVendorCommand : IRequest<int>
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

public class CreateVendorCommandHandler : IRequestHandler<CreateVendorCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateVendorCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateVendorCommand request, CancellationToken cancellationToken)
    {
        if (await _context.Vendors.AnyAsync(v => v.Code == request.Code, cancellationToken))
            throw new Exception($"رمز المورد '{request.Code}' موجود مسبقاً.");

        var vendor = new Vendor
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
        _context.Vendors.Add(vendor);
        await _context.SaveChangesAsync(cancellationToken);
        return vendor.Id;
    }
}
