using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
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
    public decimal Balance { get; set; }
    public decimal CreditLimit { get; set; }
    public int Points { get; set; }
    public string? SecondaryPhone { get; set; }
    public string? IdNumber { get; set; }
    public int? LinkedVendorId { get; set; }
    public string? LinkedVendorName { get; set; }
    public decimal LinkedVendorBalance { get; set; }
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
            .AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Account)
            .Include(c => c.LinkedVendor)
            .AsQueryable();

        query = PartySubledgerHelper.ApplyCustomerRls(query, _context, request.UserId);

        var customers = await query.OrderBy(c => c.Code).ToListAsync(cancellationToken);
        if (!customers.Any()) return new List<CustomerDto>();

        var balanceSource = await PartyBalanceService.GetBalanceSourceAsync(_context, cancellationToken);
        Dictionary<int, decimal>? dynamicBalances = null;
        Dictionary<int, (decimal Debit, decimal Credit)>? openingMap = null;
        Dictionary<int, decimal>? dynamicVendorBalances = null;
        Dictionary<int, (decimal Debit, decimal Credit)>? vendorOpeningMap = null;

        var linkedVendors = customers.Where(c => c.LinkedVendor != null).Select(c => c.LinkedVendor!).DistinctBy(v => v.Id).ToList();

        if (balanceSource == PartyBalanceSource.DynamicGL)
        {
            dynamicBalances = await PartyBalanceService.ComputeDynamicCustomerBalancesAsync(
                _context, customers.Select(c => c.Id), cancellationToken);
            openingMap = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(
                _context, customers, DateTime.Today, null, cancellationToken);

            if (linkedVendors.Any())
            {
                dynamicVendorBalances = await PartyBalanceService.ComputeDynamicVendorBalancesAsync(
                    _context, linkedVendors.Select(v => v.Id), cancellationToken);
                vendorOpeningMap = await PartySubledgerHelper.GetDedicatedVendorOpeningBalancesAsync(
                    _context, linkedVendors, DateTime.Today, null, cancellationToken);
            }
        }

        // احتساب مقاصات نقاط البيع المفتوحة/غير المرحلة لتعكس الرصيد المتاح بدقة
        var linkedCustomerIds = customers.Where(c => c.LinkedVendorId.HasValue).Select(c => c.Id).ToList();
        var pendingPosClearings = linkedCustomerIds.Any()
            ? await _context.PosPayments
                .AsNoTracking()
                .Where(p => p.Order.CustomerId.HasValue
                         && linkedCustomerIds.Contains(p.Order.CustomerId.Value)
                         && p.PaymentMethod.Code == "CLEARING"
                         && p.Order.Status == Domain.POS.Enums.PosOrderStatus.Completed
                         && p.Order.Session.Status != Domain.POS.Enums.PosSessionStatus.HardClosed)
                .GroupBy(p => p.Order.CustomerId!.Value)
                .Select(g => new { CustomerId = g.Key, Amount = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.CustomerId, x => x.Amount, cancellationToken)
            : new Dictionary<int, decimal>();

        return customers.Select(c =>
        {
            decimal bal = c.Balance;
            if (balanceSource == PartyBalanceSource.DynamicGL)
            {
                decimal txBal = dynamicBalances != null && dynamicBalances.TryGetValue(c.Id, out var d) ? d : 0m;
                decimal obBal = openingMap != null && openingMap.TryGetValue(c.Id, out var o) ? (o.Debit - o.Credit) : 0m;
                bal = txBal + obBal;
            }

            decimal linkedVendorBal = c.LinkedVendor?.Balance ?? 0m;
            if (c.LinkedVendor != null && balanceSource == PartyBalanceSource.DynamicGL)
            {
                decimal vTx = dynamicVendorBalances != null && dynamicVendorBalances.TryGetValue(c.LinkedVendor.Id, out var vd) ? vd : 0m;
                decimal vOb = vendorOpeningMap != null && vendorOpeningMap.TryGetValue(c.LinkedVendor.Id, out var vo) ? (vo.Credit - vo.Debit) : 0m;
                linkedVendorBal = vTx + vOb;
            }
            if (pendingPosClearings.TryGetValue(c.Id, out var pendingClr))
            {
                linkedVendorBal -= pendingClr;
            }

            return new CustomerDto
            {
                Id = c.Id,
                Code = c.Code,
                NameAr = c.NameAr,
                NameEn = c.NameEn,
                Phone = c.Phone,
                Email = c.Email,
                Address = c.Address,
                TaxNumber = c.TaxNumber,
                AccountId = c.AccountId,
                CategoryId = c.CategoryId,
                IsActive = c.IsActive,
                Balance = bal,
                CreditLimit = c.CreditLimit,
                Points = c.Points,
                SecondaryPhone = c.SecondaryPhone,
                IdNumber = c.IdNumber,
                LinkedVendorId = c.LinkedVendorId,
                LinkedVendorName = c.LinkedVendor?.NameAr,
                LinkedVendorBalance = linkedVendorBal,
                CategoryName = c.Category?.NameAr,
                AccountCode = c.Account?.AccountCode,
                AccountName = c.Account?.AccountNameAr
            };
        }).ToList();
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
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم العميل بالعربي مطلوب.");

        if (request.CreditLimit < 0)
            throw new Exception("الحد الائتماني لا يمكن أن يكون سالباً.");

        await CustomerValidationHelper.ValidateReferencesAsync(
            _context, null, request.AccountId, request.CategoryId, request.LinkedVendorId, cancellationToken);

        string code;
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            var existingCodes = await _context.Customers
                .AsNoTracking()
                .Where(c => c.Code.StartsWith("C"))
                .Select(c => c.Code)
                .ToListAsync(cancellationToken);

            int maxNum = 0;
            foreach (var c in existingCodes)
            {
                if (c.Length > 1 && int.TryParse(c[1..], out int parsed) && parsed > maxNum)
                    maxNum = parsed;
            }
            int next = maxNum + 1;
            code = $"C{next:D6}";
            while (await _context.Customers.AsNoTracking().AnyAsync(c => c.Code == code, cancellationToken))
            {
                next++;
                code = $"C{next:D6}";
            }
        }
        else
        {
            code = request.Code.Trim();
            if (await _context.Customers.AsNoTracking().AnyAsync(c => c.Code == code, cancellationToken))
                throw new Exception($"رمز العميل '{code}' موجود مسبقاً.");
        }

        var customer = new Customer
        {
            Code = code,
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim() ?? string.Empty,
            Phone = request.Phone?.Trim(),
            Email = request.Email?.Trim(),
            Address = request.Address?.Trim(),
            TaxNumber = request.TaxNumber?.Trim(),
            AccountId = request.AccountId,
            CategoryId = request.CategoryId,
            CreditLimit = request.CreditLimit,
            Points = request.Points,
            SecondaryPhone = request.SecondaryPhone?.Trim(),
            IdNumber = request.IdNumber?.Trim(),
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
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم العميل بالعربي مطلوب.");

        if (request.CreditLimit < 0)
            throw new Exception("الحد الائتماني لا يمكن أن يكون سالباً.");

        var customer = await _context.Customers.FindAsync(new object[] { request.Id }, cancellationToken);
        if (customer == null) return false;

        await CustomerValidationHelper.ValidateReferencesAsync(
            _context, request.Id, request.AccountId, request.CategoryId, request.LinkedVendorId, cancellationToken);

        customer.NameAr = request.NameAr.Trim();
        customer.NameEn = request.NameEn?.Trim() ?? string.Empty;
        customer.Phone = request.Phone?.Trim();
        customer.Email = request.Email?.Trim();
        customer.Address = request.Address?.Trim();
        customer.TaxNumber = request.TaxNumber?.Trim();
        customer.AccountId = request.AccountId;
        customer.CategoryId = request.CategoryId;
        customer.IsActive = request.IsActive;
        customer.CreditLimit = request.CreditLimit;
        customer.Points = request.Points;
        customer.SecondaryPhone = request.SecondaryPhone?.Trim();
        customer.IdNumber = request.IdNumber?.Trim();
        customer.LinkedVendorId = request.LinkedVendorId;
        customer.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteCustomerCommand : IRequest<bool>
{
    public int Id { get; set; }
    public bool Permanent { get; set; } = false;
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
            bool hasTransactions =
                await _context.VoucherLines.AsNoTracking().AnyAsync(vl => vl.CustomerId == request.Id, cancellationToken) ||
                await _context.JournalEntryLines.AsNoTracking().AnyAsync(jl => jl.CustomerId == request.Id, cancellationToken) ||
                await _context.SalesInvoices.AsNoTracking().AnyAsync(si => si.CustomerId == request.Id, cancellationToken) ||
                await _context.SalesQuotes.AsNoTracking().AnyAsync(sq => sq.CustomerId == request.Id, cancellationToken) ||
                await _context.PosOrders.AsNoTracking().AnyAsync(po => po.CustomerId == request.Id, cancellationToken) ||
                await _context.CustomerLedgers.AsNoTracking().AnyAsync(cl => cl.CustomerId == request.Id, cancellationToken) ||
                await _context.ClearingTransactions.AsNoTracking().AnyAsync(ct => ct.CustomerId == request.Id, cancellationToken) ||
                await _context.TradeInTransactions.AsNoTracking().AnyAsync(ti => ti.CustomerId == request.Id, cancellationToken) ||
                await _context.InventoryMovements.AsNoTracking().AnyAsync(im => im.CustomerId == request.Id, cancellationToken) ||
                await _context.FiscalYearOpeningBalances.AsNoTracking().AnyAsync(ob => ob.CustomerId == request.Id, cancellationToken);

            if (hasTransactions)
                return false;

            var userCustomers = await _context.UserCustomers.Where(uc => uc.CustomerId == request.Id).ToListAsync(cancellationToken);
            if (userCustomers.Any())
                _context.UserCustomers.RemoveRange(userCustomers);

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        customer.IsActive = false;
        customer.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class CustomerValidationHelper
{
    public static async Task ValidateReferencesAsync(
        IERPDbContext context,
        int? customerId,
        int? accountId,
        int? categoryId,
        int? linkedVendorId,
        CancellationToken cancellationToken)
    {
        if (accountId.HasValue)
        {
            var account = await context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId.Value, cancellationToken)
                ?? throw new Exception("الحساب المحاسبي المحدد للعميل غير موجود.");
            if (account.IsSummary || !account.IsActive)
                throw new Exception("حساب العميل يجب أن يكون حساباً فرعياً نشطاً.");
        }

        if (categoryId.HasValue)
        {
            var cat = await context.CustomerCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == categoryId.Value, cancellationToken)
                ?? throw new Exception("تصنيف العميل غير موجود.");
            if (!cat.IsActive)
                throw new Exception("تصنيف العميل المحدد غير نشط.");
        }

        if (linkedVendorId.HasValue)
        {
            var vendor = await context.Vendors.AsNoTracking().FirstOrDefaultAsync(v => v.Id == linkedVendorId.Value, cancellationToken)
                ?? throw new Exception("المورد المرتبط غير موجود.");

            bool alreadyLinked = await context.Customers
                .AsNoTracking()
                .AnyAsync(c => c.LinkedVendorId == linkedVendorId.Value && (!customerId.HasValue || c.Id != customerId.Value), cancellationToken);
            if (alreadyLinked)
                throw new Exception($"المورد '{vendor.NameAr}' مرتبط بعميل آخر بالفعل.");
        }
    }
}
