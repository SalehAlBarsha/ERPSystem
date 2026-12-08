using ERPSystem.Application.Accounting.Vouchers.DTOs;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Queries;

public class GetVouchersQuery : IRequest<List<VoucherDto>>
{
    public VoucherType? VoucherType { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? CurrentUserId { get; set; }
}

public class GetVouchersQueryHandler : IRequestHandler<GetVouchersQuery, List<VoucherDto>>
{
    private readonly IERPDbContext _context;

    public GetVouchersQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<VoucherDto>> Handle(GetVouchersQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Vouchers
            .Include(v => v.Account)
            .Include(v => v.Safe)
            .Include(v => v.Bank)
            .Include(v => v.Currency)
            .Include(v => v.JournalEntry)
            .AsNoTracking()
            .AsQueryable();

        if (request.VoucherType.HasValue)
            query = query.Where(v => v.VoucherType == request.VoucherType.Value);

        if (request.FromDate.HasValue)
            query = query.Where(v => v.VoucherDate >= request.FromDate.Value.Date);

        if (request.ToDate.HasValue)
            query = query.Where(v => v.VoucherDate < request.ToDate.Value.Date.AddDays(1));

        if (!string.IsNullOrEmpty(request.CurrentUserId))
        {
            query = query.Where(v =>
                (!v.SafeId.HasValue || _context.UserSafes.Any(us => us.SafeId == v.SafeId.Value && us.UserId == request.CurrentUserId)) &&
                (!v.BankId.HasValue || _context.UserBanks.Any(ub => ub.BankId == v.BankId.Value && ub.UserId == request.CurrentUserId)) &&
                (v.SafeId.HasValue || v.BankId.HasValue || _context.UserAccounts.Any(ua => ua.AccountId == v.AccountId && ua.UserId == request.CurrentUserId)));
        }

        return await query.OrderByDescending(v => v.VoucherDate)
            .Select(v => new VoucherDto
            {
                Id = v.Id,
                VoucherNumber = v.VoucherNumber,
                VoucherType = v.VoucherType,
                VoucherDate = v.VoucherDate,
                TotalAmount = v.TotalAmount,
                AccountId = v.AccountId,
                AccountCode = v.Account.AccountCode,
                AccountNameAr = v.Account.AccountNameAr,
                PaymentMethod = v.PaymentMethod,
                SafeId = v.SafeId,
                SafeName = v.Safe != null ? v.Safe.NameAr : null,
                BankId = v.BankId,
                BankName = v.Bank != null ? v.Bank.NameAr : null,
                CurrencyId = v.CurrencyId,
                CurrencyCode = v.Currency != null ? v.Currency.Code : string.Empty,
                ExchangeRate = v.ExchangeRate,
                CheckNumber = v.CheckNumber,
                CheckDate = v.CheckDate,
                CheckBankName = v.CheckBankName,
                CheckStatus = v.CheckStatus,
                CheckClearedDate = v.CheckClearedDate,
                CheckClearingJournalEntryId = v.CheckClearingJournalEntryId,
                CheckBounceReason = v.CheckBounceReason,
                Description = v.Description,
                Reference = v.Reference,
                JournalEntryId = v.JournalEntryId,
                JournalEntryNumber = v.JournalEntry != null ? v.JournalEntry.EntryNumber : null,
                JournalEntryStatus = v.JournalEntry != null ? v.JournalEntry.Status : null
            }).ToListAsync(cancellationToken);
    }
}

public class GetVoucherByIdQuery : IRequest<VoucherDto>
{
    public int Id { get; set; }
    public string? CurrentUserId { get; set; }
}

public class GetVoucherByIdQueryHandler : IRequestHandler<GetVoucherByIdQuery, VoucherDto>
{
    private readonly IERPDbContext _context;

    public GetVoucherByIdQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<VoucherDto> Handle(GetVoucherByIdQuery request, CancellationToken cancellationToken)
    {
        var voucher = await _context.Vouchers
            .Include(v => v.Account)
            .Include(v => v.Safe)
            .Include(v => v.Bank)
            .Include(v => v.Currency)
            .Include(v => v.JournalEntry)
            .Include(v => v.Lines)
                .ThenInclude(l => l.Account)
            .Include(v => v.Lines)
                .ThenInclude(l => l.CostCenter)
            .Include(v => v.Lines)
                .ThenInclude(l => l.Customer)
            .Include(v => v.Lines)
                .ThenInclude(l => l.Vendor)
            .Include(v => v.Allocations)
                .ThenInclude(a => a.SalesInvoice)
            .Include(v => v.Allocations)
                .ThenInclude(a => a.PurchaseInvoice)
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (voucher == null)
            throw new KeyNotFoundException("السند غير موجود");

        if (!string.IsNullOrEmpty(request.CurrentUserId))
        {
            if (voucher.SafeId.HasValue && !await _context.UserSafes.AsNoTracking().AnyAsync(us => us.SafeId == voucher.SafeId.Value && us.UserId == request.CurrentUserId, cancellationToken))
                throw new UnauthorizedAccessException("ليس لديك صلاحية على هذه الخزينة.");
            if (voucher.BankId.HasValue && !await _context.UserBanks.AsNoTracking().AnyAsync(ub => ub.BankId == voucher.BankId.Value && ub.UserId == request.CurrentUserId, cancellationToken))
                throw new UnauthorizedAccessException("ليس لديك صلاحية على هذا البنك.");
        }

        return new VoucherDto
        {
            Id = voucher.Id,
            VoucherNumber = voucher.VoucherNumber,
            VoucherType = voucher.VoucherType,
            VoucherDate = voucher.VoucherDate,
            TotalAmount = voucher.TotalAmount,
            AccountId = voucher.AccountId,
            AccountCode = voucher.Account.AccountCode,
            AccountNameAr = voucher.Account.AccountNameAr,
            PaymentMethod = voucher.PaymentMethod,
            SafeId = voucher.SafeId,
            SafeName = voucher.Safe?.NameAr,
            BankId = voucher.BankId,
            BankName = voucher.Bank?.NameAr,
            CurrencyId = voucher.CurrencyId,
            CurrencyCode = voucher.Currency?.Code ?? string.Empty,
            ExchangeRate = voucher.ExchangeRate,
            CheckNumber = voucher.CheckNumber,
            CheckDate = voucher.CheckDate,
            CheckBankName = voucher.CheckBankName,
            CheckStatus = voucher.CheckStatus,
            CheckClearedDate = voucher.CheckClearedDate,
            CheckClearingJournalEntryId = voucher.CheckClearingJournalEntryId,
            CheckBounceReason = voucher.CheckBounceReason,
            Description = voucher.Description,
            Reference = voucher.Reference,
            JournalEntryId = voucher.JournalEntryId,
            JournalEntryNumber = voucher.JournalEntry?.EntryNumber,
            JournalEntryStatus = voucher.JournalEntry?.Status,
            Lines = voucher.Lines.Select(l => new VoucherLineDto
            {
                Id = l.Id,
                AccountId = l.AccountId,
                AccountCode = l.Account.AccountCode,
                AccountNameAr = l.Account.AccountNameAr,
                CustomerId = l.CustomerId,
                CustomerName = l.Customer?.NameAr,
                VendorId = l.VendorId,
                VendorName = l.Vendor?.NameAr,
                CostCenterId = l.CostCenterId,
                CostCenterName = l.CostCenter?.NameAr,
                Amount = l.Amount,
                Description = l.Description
            }).ToList(),
            Allocations = voucher.Allocations.Select(a => new VoucherAllocationDto
            {
                Id = a.Id,
                SalesInvoiceId = a.SalesInvoiceId,
                PurchaseInvoiceId = a.PurchaseInvoiceId,
                InvoiceNumber = a.SalesInvoice != null ? a.SalesInvoice.InvoiceNumber : (a.PurchaseInvoice != null ? a.PurchaseInvoice.InvoiceNumber : string.Empty),
                InvoiceDate = a.SalesInvoice != null ? a.SalesInvoice.InvoiceDate : (a.PurchaseInvoice != null ? a.PurchaseInvoice.InvoiceDate : a.AllocationDate),
                InvoiceTotalAmount = a.SalesInvoice != null ? a.SalesInvoice.TotalAmount : (a.PurchaseInvoice != null ? a.PurchaseInvoice.TotalAmount : 0m),
                AllocatedAmount = a.AllocatedAmount,
                AllocationDate = a.AllocationDate,
                Notes = a.Notes
            }).ToList()
        };
    }
}

public class GetVouchersPagedQuery : IRequest<PagedResult<VoucherDto>>
{
    public VoucherType? VoucherType { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
    public string? SortLabel { get; set; }
    public string? SortDirection { get; set; }
    public string? CurrentUserId { get; set; }
}

public class GetVouchersPagedQueryHandler : IRequestHandler<GetVouchersPagedQuery, PagedResult<VoucherDto>>
{
    private readonly IERPDbContext _context;
    public GetVouchersPagedQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<VoucherDto>> Handle(GetVouchersPagedQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Vouchers
            .Include(v => v.Account)
            .Include(v => v.Safe)
            .Include(v => v.Bank)
            .Include(v => v.Currency)
            .Include(v => v.JournalEntry)
            .AsNoTracking()
            .AsQueryable();

        if (request.VoucherType.HasValue)
            query = query.Where(v => v.VoucherType == request.VoucherType.Value);

        if (request.FromDate.HasValue)
            query = query.Where(v => v.VoucherDate >= request.FromDate.Value.Date);

        if (request.ToDate.HasValue)
            query = query.Where(v => v.VoucherDate < request.ToDate.Value.Date.AddDays(1));

        if (!string.IsNullOrEmpty(request.CurrentUserId))
        {
            query = query.Where(v =>
                (!v.SafeId.HasValue || _context.UserSafes.Any(us => us.SafeId == v.SafeId.Value && us.UserId == request.CurrentUserId)) &&
                (!v.BankId.HasValue || _context.UserBanks.Any(ub => ub.BankId == v.BankId.Value && ub.UserId == request.CurrentUserId)) &&
                (v.SafeId.HasValue || v.BankId.HasValue || _context.UserAccounts.Any(ua => ua.AccountId == v.AccountId && ua.UserId == request.CurrentUserId)));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            query = query.Where(v =>
                v.VoucherNumber.Contains(request.Search) ||
                (v.Description != null && v.Description.Contains(request.Search)) ||
                (v.Reference != null && v.Reference.Contains(request.Search)) ||
                (v.Safe != null && v.Safe.NameAr.Contains(request.Search)) ||
                (v.Bank != null && v.Bank.NameAr.Contains(request.Search)) ||
                v.Account.AccountNameAr.Contains(request.Search));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        // Sorting
        if (!string.IsNullOrWhiteSpace(request.SortLabel))
        {
            query = request.SortLabel switch
            {
                "VoucherNumber" => request.SortDirection == "Descending" ? query.OrderByDescending(v => v.VoucherNumber) : query.OrderBy(v => v.VoucherNumber),
                "VoucherDate" => request.SortDirection == "Descending" ? query.OrderByDescending(v => v.VoucherDate) : query.OrderBy(v => v.VoucherDate),
                "TotalAmount" => request.SortDirection == "Descending" ? query.OrderByDescending(v => v.TotalAmount) : query.OrderBy(v => v.TotalAmount),
                "AccountNameAr" => request.SortDirection == "Descending" ? query.OrderByDescending(v => v.Account.AccountNameAr) : query.OrderBy(v => v.Account.AccountNameAr),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(v => v.VoucherDate) : query.OrderBy(v => v.VoucherDate)
            };
        }
        else
        {
            query = query.OrderByDescending(v => v.VoucherDate).ThenByDescending(v => v.Id);
        }

        var itemsQuery = query;
        if (request.PageSize > 0)
        {
            itemsQuery = itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        var mapped = await itemsQuery.Select(v => new VoucherDto
        {
            Id = v.Id,
            VoucherNumber = v.VoucherNumber,
            VoucherType = v.VoucherType,
            VoucherDate = v.VoucherDate,
            TotalAmount = v.TotalAmount,
            AccountId = v.AccountId,
            AccountCode = v.Account.AccountCode,
            AccountNameAr = v.Account.AccountNameAr,
            PaymentMethod = v.PaymentMethod,
            SafeId = v.SafeId,
            SafeName = v.Safe != null ? v.Safe.NameAr : null,
            BankId = v.BankId,
            BankName = v.Bank != null ? v.Bank.NameAr : null,
            CurrencyId = v.CurrencyId,
            CurrencyCode = v.Currency != null ? v.Currency.Code : string.Empty,
            ExchangeRate = v.ExchangeRate,
            CheckNumber = v.CheckNumber,
            CheckDate = v.CheckDate,
            CheckBankName = v.CheckBankName,
            CheckStatus = v.CheckStatus,
            CheckClearedDate = v.CheckClearedDate,
            CheckClearingJournalEntryId = v.CheckClearingJournalEntryId,
            CheckBounceReason = v.CheckBounceReason,
            Description = v.Description,
            Reference = v.Reference,
            JournalEntryId = v.JournalEntryId,
            JournalEntryNumber = v.JournalEntry != null ? v.JournalEntry.EntryNumber : null,
            JournalEntryStatus = v.JournalEntry != null ? v.JournalEntry.Status : null
        }).ToListAsync(cancellationToken);

        return new PagedResult<VoucherDto>(mapped, totalItems, request.PageNumber, request.PageSize);
    }
}
