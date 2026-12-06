using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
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
            .AsNoTracking()
            .Include(v => v.Category)
            .Include(v => v.Account)
            .Include(v => v.LinkedCustomer)
            .AsQueryable();

        query = PartySubledgerHelper.ApplyVendorRls(query, _context, request.UserId);

        var vendors = await query.OrderBy(v => v.Code).ToListAsync(cancellationToken);
        if (!vendors.Any()) return new List<VendorDto>();

        var balanceSource = await PartyBalanceService.GetBalanceSourceAsync(_context, cancellationToken);
        Dictionary<int, decimal>? dynamicBalances = null;
        Dictionary<int, (decimal Debit, decimal Credit)>? openingMap = null;

        if (balanceSource == PartyBalanceSource.DynamicGL)
        {
            dynamicBalances = await PartyBalanceService.ComputeDynamicVendorBalancesAsync(
                _context, vendors.Select(v => v.Id), cancellationToken);
            openingMap = await PartySubledgerHelper.GetDedicatedVendorOpeningBalancesAsync(
                _context, vendors, DateTime.Today, null, cancellationToken);
        }

        return vendors.Select(v =>
        {
            decimal bal = v.Balance;
            if (balanceSource == PartyBalanceSource.DynamicGL)
            {
                decimal txBal = dynamicBalances != null && dynamicBalances.TryGetValue(v.Id, out var d) ? d : 0m;
                decimal obBal = openingMap != null && openingMap.TryGetValue(v.Id, out var o) ? (o.Credit - o.Debit) : 0m;
                bal = txBal + obBal;
            }

            return new VendorDto
            {
                Id = v.Id,
                Code = v.Code,
                NameAr = v.NameAr,
                NameEn = v.NameEn,
                Phone = v.Phone,
                Email = v.Email,
                Address = v.Address,
                TaxNumber = v.TaxNumber,
                AccountId = v.AccountId,
                CategoryId = v.CategoryId,
                IsActive = v.IsActive,
                Balance = bal,
                LinkedCustomerId = v.LinkedCustomer?.Id,
                CategoryName = v.Category?.NameAr,
                AccountCode = v.Account?.AccountCode,
                AccountName = v.Account?.AccountNameAr
            };
        }).ToList();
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
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم المورد بالعربي مطلوب.");

        await VendorValidationHelper.ValidateReferencesAsync(
            _context, null, request.AccountId, request.CategoryId, request.LinkedCustomerId, cancellationToken);

        string code;
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            var existingCodes = await _context.Vendors
                .AsNoTracking()
                .Where(v => v.Code.StartsWith("V"))
                .Select(v => v.Code)
                .ToListAsync(cancellationToken);

            int maxNum = 0;
            foreach (var vCode in existingCodes)
            {
                if (vCode.Length > 1 && int.TryParse(vCode[1..], out int parsed) && parsed > maxNum)
                    maxNum = parsed;
            }
            int next = maxNum + 1;
            code = $"V{next:D6}";
            while (await _context.Vendors.AsNoTracking().AnyAsync(v => v.Code == code, cancellationToken))
            {
                next++;
                code = $"V{next:D6}";
            }
        }
        else
        {
            code = request.Code.Trim();
            if (await _context.Vendors.AsNoTracking().AnyAsync(v => v.Code == code, cancellationToken))
                throw new Exception($"رمز المورد '{code}' موجود مسبقاً.");
        }

        var vendor = new Vendor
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
                customer.UpdatedAt = DateTime.UtcNow;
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
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم المورد بالعربي مطلوب.");

        var vendor = await _context.Vendors.FindAsync(new object[] { request.Id }, cancellationToken);
        if (vendor == null) return false;

        await VendorValidationHelper.ValidateReferencesAsync(
            _context, request.Id, request.AccountId, request.CategoryId, request.LinkedCustomerId, cancellationToken);

        vendor.NameAr = request.NameAr.Trim();
        vendor.NameEn = request.NameEn?.Trim() ?? string.Empty;
        vendor.Phone = request.Phone?.Trim();
        vendor.Email = request.Email?.Trim();
        vendor.Address = request.Address?.Trim();
        vendor.TaxNumber = request.TaxNumber?.Trim();
        vendor.AccountId = request.AccountId;
        vendor.CategoryId = request.CategoryId;
        vendor.IsActive = request.IsActive;
        vendor.UpdatedAt = DateTime.UtcNow;

        var oldCustomers = await _context.Customers
            .Where(c => c.LinkedVendorId == vendor.Id)
            .ToListAsync(cancellationToken);
        foreach (var oldc in oldCustomers)
        {
            oldc.LinkedVendorId = null;
            oldc.UpdatedAt = DateTime.UtcNow;
        }

        if (request.LinkedCustomerId.HasValue)
        {
            var newCustomer = await _context.Customers.FindAsync(new object[] { request.LinkedCustomerId.Value }, cancellationToken);
            if (newCustomer != null)
            {
                newCustomer.LinkedVendorId = vendor.Id;
                newCustomer.UpdatedAt = DateTime.UtcNow;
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
            bool hasTransactions =
                await _context.VoucherLines.AsNoTracking().AnyAsync(vl => vl.VendorId == request.Id, cancellationToken) ||
                await _context.JournalEntryLines.AsNoTracking().AnyAsync(jl => jl.VendorId == request.Id, cancellationToken) ||
                await _context.PurchaseOrders.AsNoTracking().AnyAsync(po => po.VendorId == request.Id, cancellationToken) ||
                await _context.GoodsReceipts.AsNoTracking().AnyAsync(gr => gr.VendorId == request.Id, cancellationToken) ||
                await _context.SupplierQuotations.AsNoTracking().AnyAsync(sq => sq.VendorId == request.Id, cancellationToken) ||
                await _context.SupplierFollowUps.AsNoTracking().AnyAsync(sf => sf.VendorId == request.Id, cancellationToken) ||
                await _context.VendorLedgers.AsNoTracking().AnyAsync(vl => vl.VendorId == request.Id, cancellationToken) ||
                await _context.ClearingTransactions.AsNoTracking().AnyAsync(ct => ct.VendorId == request.Id, cancellationToken) ||
                await _context.InventoryMovements.AsNoTracking().AnyAsync(im => im.VendorId == request.Id, cancellationToken) ||
                await _context.FiscalYearOpeningBalances.AsNoTracking().AnyAsync(ob => ob.VendorId == request.Id, cancellationToken);

            if (hasTransactions)
                return false;

            var linkedCustomers = await _context.Customers.Where(c => c.LinkedVendorId == request.Id).ToListAsync(cancellationToken);
            foreach (var c in linkedCustomers)
            {
                c.LinkedVendorId = null;
                c.UpdatedAt = DateTime.UtcNow;
            }

            var userVendors = await _context.UserVendors.Where(uv => uv.VendorId == request.Id).ToListAsync(cancellationToken);
            if (userVendors.Any())
                _context.UserVendors.RemoveRange(userVendors);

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

internal static class VendorValidationHelper
{
    public static async Task ValidateReferencesAsync(
        IERPDbContext context,
        int? vendorId,
        int? accountId,
        int? categoryId,
        int? linkedCustomerId,
        CancellationToken cancellationToken)
    {
        if (accountId.HasValue)
        {
            var account = await context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId.Value, cancellationToken)
                ?? throw new Exception("الحساب المحاسبي المحدد للمورد غير موجود.");
            if (account.IsSummary || !account.IsActive)
                throw new Exception("حساب المورد يجب أن يكون حساباً فرعياً نشطاً.");
        }

        if (categoryId.HasValue)
        {
            var cat = await context.VendorCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == categoryId.Value, cancellationToken)
                ?? throw new Exception("تصنيف المورد غير موجود.");
            if (!cat.IsActive)
                throw new Exception("تصنيف المورد المحدد غير نشط.");
        }

        if (linkedCustomerId.HasValue)
        {
            var customer = await context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == linkedCustomerId.Value, cancellationToken)
                ?? throw new Exception("العميل المرتبط غير موجود.");

            if (customer.LinkedVendorId.HasValue && (!vendorId.HasValue || customer.LinkedVendorId.Value != vendorId.Value))
                throw new Exception($"العميل '{customer.NameAr}' مرتبط بمورد آخر بالفعل.");
        }
    }
}
