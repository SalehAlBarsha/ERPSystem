using ERPSystem.Application.Accounting.Vouchers.DTOs;
using ERPSystem.Application.Common.Interfaces;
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
