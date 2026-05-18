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
            .Include(v => v.RelatedAccount)
            .Include(v => v.CostCenter)
            .Include(v => v.JournalEntry)
            .AsNoTracking()
            .AsQueryable();

        if (request.VoucherType.HasValue)
            query = query.Where(v => v.VoucherType == request.VoucherType.Value);

        if (request.FromDate.HasValue)
            query = query.Where(v => v.VoucherDate >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(v => v.VoucherDate <= request.ToDate.Value);

        var vouchers = await query
            .OrderByDescending(v => v.VoucherDate)
            .ThenByDescending(v => v.VoucherNumber)
            .ToListAsync(cancellationToken);

        return vouchers.Select(v => new VoucherDto
        {
            Id = v.Id,
            VoucherNumber = v.VoucherNumber,
            VoucherType = v.VoucherType,
            VoucherDate = v.VoucherDate,
            Amount = v.Amount,
            AccountId = v.AccountId,
            AccountCode = v.Account?.AccountCode ?? "",
            AccountNameAr = v.Account?.AccountNameAr ?? "",
            RelatedAccountId = v.RelatedAccountId,
            RelatedAccountCode = v.RelatedAccount?.AccountCode ?? "",
            RelatedAccountNameAr = v.RelatedAccount?.AccountNameAr ?? "",
            CostCenterId = v.CostCenterId,
            CostCenterName = v.CostCenter?.NameAr,
            Description = v.Description,
            Reference = v.Reference,
            JournalEntryId = v.JournalEntryId,
            JournalEntryNumber = v.JournalEntry?.EntryNumber
        }).ToList();
    }
}
