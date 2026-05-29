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
            .Include(v => v.JournalEntry)
            .AsNoTracking()
            .AsQueryable();

        if (request.VoucherType.HasValue)
            query = query.Where(v => v.VoucherType == request.VoucherType.Value);

        if (request.FromDate.HasValue)
            query = query.Where(v => v.VoucherDate >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(v => v.VoucherDate <= request.ToDate.Value);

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
                CheckNumber = v.CheckNumber,
                CheckDate = v.CheckDate,
                CheckBankName = v.CheckBankName,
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
            .Include(v => v.JournalEntry)
            .Include(v => v.Lines)
                .ThenInclude(l => l.Account)
            .Include(v => v.Lines)
                .ThenInclude(l => l.CostCenter)
            .Include(v => v.Lines)
                .ThenInclude(l => l.Customer)
            .Include(v => v.Lines)
                .ThenInclude(l => l.Vendor)
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (voucher == null)
            throw new Exception("السند غير موجود");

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
            CheckNumber = voucher.CheckNumber,
            CheckDate = voucher.CheckDate,
            CheckBankName = voucher.CheckBankName,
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
            .Include(v => v.JournalEntry)
            .AsNoTracking()
            .AsQueryable();

        if (request.VoucherType.HasValue)
            query = query.Where(v => v.VoucherType == request.VoucherType.Value);

        if (request.FromDate.HasValue)
            query = query.Where(v => v.VoucherDate >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(v => v.VoucherDate <= request.ToDate.Value);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            query = query.Where(v => v.VoucherNumber.Contains(request.Search) || (v.Description != null && v.Description.Contains(request.Search)));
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
            CheckNumber = v.CheckNumber,
            CheckDate = v.CheckDate,
            CheckBankName = v.CheckBankName,
            Description = v.Description,
            Reference = v.Reference,
            JournalEntryId = v.JournalEntryId,
            JournalEntryNumber = v.JournalEntry != null ? v.JournalEntry.EntryNumber : null,
            JournalEntryStatus = v.JournalEntry != null ? v.JournalEntry.Status : null
        }).ToListAsync(cancellationToken);

        return new PagedResult<VoucherDto>(mapped, totalItems, request.PageNumber, request.PageSize);
    }
}
