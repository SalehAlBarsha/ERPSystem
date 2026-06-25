using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Linq.Expressions;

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
    public decimal Balance { get; set; }
    public decimal CreditLimit { get; set; }
    public int Points { get; set; }
    public string? SecondaryPhone { get; set; }
    public string? IdNumber { get; set; }
    public int? LinkedVendorId { get; set; }
    public string? CategoryName { get; set; }
    public string? AccountCode { get; set; }
    public string? AccountName { get; set; }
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
        var query = _context.Customers
            .Include(c => c.Category)
            .Include(c => c.Account)
            .AsQueryable();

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
                AccountId = c.AccountId, CategoryId = c.CategoryId, IsActive = c.IsActive,
                Balance = c.Balance, CreditLimit = c.CreditLimit, Points = c.Points,
                SecondaryPhone = c.SecondaryPhone, IdNumber = c.IdNumber, LinkedVendorId = c.LinkedVendorId,
                CategoryName = c.Category != null ? c.Category.NameAr : null,
                AccountCode = c.Account != null ? c.Account.AccountCode : null,
                AccountName = c.Account != null ? c.Account.AccountNameAr : null
            })
            .ToListAsync(cancellationToken);
    }
}

public class CreateCustomerCommand : IRequest<int>
{
    public string? LocalId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public int? AccountId { get; set; }
    public int? CategoryId { get; set; }
    public decimal CreditLimit { get; set; }
    public int Points { get; set; }
    public string? SecondaryPhone { get; set; }
    public string? IdNumber { get; set; }
    public int? LinkedVendorId { get; set; }
}

public class CreateCustomerCommandHandler : IRequestHandler<CreateCustomerCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateCustomerCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        // If no code provided, generate an automatic sequential code
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            var maxId = await _context.Customers.MaxAsync(c => (int?)c.Id, cancellationToken) ?? 0;
            var next = maxId + 1;
            request.Code = $"C{next:D6}"; // Example: C000001
        }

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
            CreditLimit = request.CreditLimit,
            Points = request.Points,
            SecondaryPhone = request.SecondaryPhone,
            IdNumber = request.IdNumber,
            LinkedVendorId = request.LinkedVendorId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.Customers.Add(customer);
        await _context.SaveChangesAsync(cancellationToken);
        return customer.Id;
    }
}

public class UpdateCustomerCommand : IRequest<bool>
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
    public decimal CreditLimit { get; set; }
    public int Points { get; set; }
    public string? SecondaryPhone { get; set; }
    public string? IdNumber { get; set; }
    public int? LinkedVendorId { get; set; }
}

public class UpdateCustomerCommandHandler : IRequestHandler<UpdateCustomerCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateCustomerCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await _context.Customers.FindAsync(new object[] { request.Id }, cancellationToken);
        if (customer == null) return false;

        customer.NameAr = request.NameAr;
        customer.NameEn = request.NameEn ?? string.Empty;
        customer.Phone = request.Phone;
        customer.Email = request.Email;
        customer.Address = request.Address;
        customer.TaxNumber = request.TaxNumber;
        customer.AccountId = request.AccountId;
        customer.CategoryId = request.CategoryId;
        customer.IsActive = request.IsActive;
        customer.CreditLimit = request.CreditLimit;
        customer.Points = request.Points;
        customer.SecondaryPhone = request.SecondaryPhone;
        customer.IdNumber = request.IdNumber;
        customer.LinkedVendorId = request.LinkedVendorId;
        customer.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteCustomerCommand : IRequest<bool>
{
    public int Id { get; set; }
    public bool Permanent { get; set; } = false; // if true, attempt permanent delete; otherwise archive (soft-delete)
}

public class DeleteCustomerCommandHandler : IRequestHandler<DeleteCustomerCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteCustomerCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await _context.Customers.FindAsync(new object[] { request.Id }, cancellationToken);
        if (customer == null) return false;

        if (request.Permanent)
        {
            // Prevent permanent delete if there are related transactions in known tables
            var hasVoucherLines = await _context.VoucherLines.AnyAsync(vl => vl.CustomerId == request.Id, cancellationToken);
            var hasJournalLines = await _context.JournalEntryLines.AnyAsync(jl => jl.CustomerId == request.Id, cancellationToken);
            if (hasVoucherLines || hasJournalLines)
            {
                return false;
            }

            // Additionally check for common optional entities (Invoices, Payments, Orders) by reflection if they exist in the context
            var dbContextType = _context.GetType();
            var optionalChecks = new (string DbSetName, string ForeignKey)[ ]
            {
                ("Invoices", "CustomerId"),
                ("Payments", "CustomerId"),
                ("Orders", "CustomerId"),
                ("SalesInvoices", "CustomerId"),
                ("PurchaseInvoices", "VendorId") // vendor-side invoice check is useful for vendors
            };

            foreach (var (dbSetName, fk) in optionalChecks)
            {
                var prop = dbContextType.GetProperty(dbSetName);
                if (prop == null) continue;

                var dbSet = prop.GetValue(_context);
                if (dbSet == null) continue;

                // Build EF query: ((IQueryable)dbSet).AnyAsync(x => EF.Property<int?>(x, fk) == request.Id)
                var queryable = dbSet as IQueryable<object>;
                if (queryable == null) continue;

                // Use LINQ Any via provider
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

            // Safe to permanently remove
            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        // Archive (soft-delete)
        customer.IsActive = false;
        customer.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
