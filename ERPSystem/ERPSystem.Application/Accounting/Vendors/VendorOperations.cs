using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Linq.Expressions;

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
    public decimal Balance { get; set; }
    public int? LinkedCustomerId { get; set; }
    public string? CategoryName { get; set; }
    public string? AccountCode { get; set; }
    public string? AccountName { get; set; }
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
        var query = _context.Vendors
            .Include(v => v.Category)
            .Include(v => v.Account)
            .Include(v => v.LinkedCustomer)
            .AsQueryable();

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
                AccountId = v.AccountId, CategoryId = v.CategoryId, IsActive = v.IsActive,
                Balance = v.Balance,
                LinkedCustomerId = v.LinkedCustomer != null ? v.LinkedCustomer.Id : null,
                CategoryName = v.Category != null ? v.Category.NameAr : null,
                AccountCode = v.Account != null ? v.Account.AccountCode : null,
                AccountName = v.Account != null ? v.Account.AccountNameAr : null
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
    public int? LinkedCustomerId { get; set; }
}

public class CreateVendorCommandHandler : IRequestHandler<CreateVendorCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateVendorCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateVendorCommand request, CancellationToken cancellationToken)
    {
        // If no code provided, generate an automatic sequential code
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            var maxId = await _context.Vendors.MaxAsync(v => (int?)v.Id, cancellationToken) ?? 0;
            var next = maxId + 1;
            request.Code = $"V{next:D6}"; // Example: V000001
        }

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

        if (request.LinkedCustomerId.HasValue)
        {
            var customer = await _context.Customers.FindAsync(new object[] { request.LinkedCustomerId.Value }, cancellationToken);
            if (customer != null)
            {
                customer.LinkedVendorId = vendor.Id;
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        return vendor.Id;
    }
}

public class UpdateVendorCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public int? AccountId { get; set; }
    public int? CategoryId { get; set; }
    public bool IsActive { get; set; }
    public int? LinkedCustomerId { get; set; }
}

public class UpdateVendorCommandHandler : IRequestHandler<UpdateVendorCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateVendorCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateVendorCommand request, CancellationToken cancellationToken)
    {
        var vendor = await _context.Vendors.FindAsync(new object[] { request.Id }, cancellationToken);
        if (vendor == null) return false;

        vendor.NameAr = request.NameAr;
        vendor.NameEn = request.NameEn ?? string.Empty;
        vendor.Phone = request.Phone;
        vendor.Email = request.Email;
        vendor.Address = request.Address;
        vendor.TaxNumber = request.TaxNumber;
        vendor.AccountId = request.AccountId;
        vendor.CategoryId = request.CategoryId;
        vendor.IsActive = request.IsActive;
        vendor.UpdatedAt = DateTime.UtcNow;

        // Update LinkedCustomer
        // Clear any old customer linking to this vendor
        var oldCustomers = await _context.Customers
            .Where(c => c.LinkedVendorId == vendor.Id)
            .ToListAsync(cancellationToken);
        foreach (var oldc in oldCustomers)
        {
            oldc.LinkedVendorId = null;
        }

        if (request.LinkedCustomerId.HasValue)
        {
            var newCustomer = await _context.Customers.FindAsync(new object[] { request.LinkedCustomerId.Value }, cancellationToken);
            if (newCustomer != null)
            {
                newCustomer.LinkedVendorId = vendor.Id;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteVendorCommand : IRequest<bool>
{
    public int Id { get; set; }
    public bool Permanent { get; set; } = false;
}

public class DeleteVendorCommandHandler : IRequestHandler<DeleteVendorCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteVendorCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteVendorCommand request, CancellationToken cancellationToken)
    {
        var vendor = await _context.Vendors.FindAsync(new object[] { request.Id }, cancellationToken);
        if (vendor == null) return false;

        if (request.Permanent)
        {
            var hasVoucherLines = await _context.VoucherLines.AnyAsync(vl => vl.VendorId == request.Id, cancellationToken);
            var hasJournalLines = await _context.JournalEntryLines.AnyAsync(jl => jl.VendorId == request.Id, cancellationToken);
            if (hasVoucherLines || hasJournalLines)
            {
                return false;
            }

            var dbContextType = _context.GetType();
            var optionalChecks = new (string DbSetName, string ForeignKey)[]
            {
                ("Invoices", "VendorId"),
                ("Payments", "VendorId"),
                ("Orders", "VendorId"),
                ("PurchaseInvoices", "VendorId"),
                ("SalesInvoices", "CustomerId") // sales invoices may reference customers, keep vendor entry for completeness
            };

            foreach (var (dbSetName, fk) in optionalChecks)
            {
                var prop = dbContextType.GetProperty(dbSetName);
                if (prop == null) continue;

                var dbSet = prop.GetValue(_context);
                if (dbSet == null) continue;

                var queryable = dbSet as IQueryable<object>;
                if (queryable == null) continue;

                var parameter = global::System.Linq.Expressions.Expression.Parameter(queryable.ElementType, "x");
                var property = global::System.Linq.Expressions.Expression.Call(
                    typeof(Microsoft.EntityFrameworkCore.EF),
                    "Property",
                    new Type[] { typeof(int?) },
                    parameter,
                    global::System.Linq.Expressions.Expression.Constant(fk));
                var idConst = global::System.Linq.Expressions.Expression.Constant(request.Id, typeof(int?));
                var body = global::System.Linq.Expressions.Expression.Equal(property, idConst);
                var lambda = global::System.Linq.Expressions.Expression.Lambda(body, parameter);

                var anyMethod = typeof(global::System.Linq.Queryable).GetMethods().FirstOrDefault(m => m.Name == "Any" && m.GetParameters().Length == 2);
                if (anyMethod == null) continue;
                var genericAny = anyMethod.MakeGenericMethod(queryable.ElementType);
                try
                {
                    var result = (bool)genericAny.Invoke(null, new object[] { queryable, lambda });
                    if (result) return false;
                }
                catch
                {
                    // ignore reflection-based check errors
                }
            }

            _context.Vendors.Remove(vendor);
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        vendor.IsActive = false;
        vendor.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
