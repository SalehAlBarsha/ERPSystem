using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Queries;

public class GetJournalEntriesQuery : IRequest<List<JournalEntryDto>>
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public JournalEntryStatus? Status { get; set; }
    public bool? IsDistributed { get; set; }
}

public class GetJournalEntriesQueryHandler : IRequestHandler<GetJournalEntriesQuery, List<JournalEntryDto>>
{
    private readonly IERPDbContext _context;

    public GetJournalEntriesQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<JournalEntryDto>> Handle(GetJournalEntriesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.JournalEntries
            .Include(j => j.Currency)
            .Include(j => j.Lines)
                .ThenInclude(l => l.Account)
            .Include(j => j.Lines)
                .ThenInclude(l => l.CostCenter)
            .Include(j => j.Lines)
                .ThenInclude(l => l.Customer)
            .Include(j => j.Lines)
                .ThenInclude(l => l.Vendor)
            .AsQueryable();

        // Date filters
        if (request.FromDate.HasValue)
            query = query.Where(j => j.EntryDate >= request.FromDate.Value);
        if (request.ToDate.HasValue)
            query = query.Where(j => j.EntryDate <= request.ToDate.Value);

        // Status filter
        if (request.Status.HasValue)
            query = query.Where(j => j.Status == request.Status.Value);

        var entries = await query
            .OrderByDescending(j => j.EntryDate)
            .ThenByDescending(j => j.EntryNumber)
            .ToListAsync(cancellationToken);

        var result = entries.Select(e =>
        {
            var allLinesHaveCostCenter = e.Lines.All(l => l.CostCenterId.HasValue);
            return new JournalEntryDto
            {
                Id = e.Id,
                EntryNumber = e.EntryNumber,
                EntryDate = e.EntryDate,
                Description = e.Description,
                Reference = e.Reference,
                Status = e.Status,
                TotalDebit = e.Lines.Sum(l => l.DebitAmount),
                TotalCredit = e.Lines.Sum(l => l.CreditAmount),
                IsDistributed = e.Lines.Any() && allLinesHaveCostCenter,
                CurrencyId = e.CurrencyId,
                CurrencyName = e.Currency?.Code ?? "",
                ExchangeRate = e.ExchangeRate,
                Lines = e.Lines.OrderBy(l => l.LineOrder).Select(l => new JournalEntryLineDto
                {
                    Id = l.Id,
                    AccountId = l.AccountId,
                    AccountCode = l.Account?.AccountCode ?? "",
                    AccountNameAr = l.Account?.AccountNameAr ?? "",
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    Description = l.Description,
                    LineOrder = l.LineOrder,
                    CostCenterId = l.CostCenterId,
                    CostCenterName = l.CostCenter?.NameAr,
                    CustomerId = l.CustomerId,
                    CustomerName = l.Customer?.NameAr,
                    VendorId = l.VendorId,
                    VendorName = l.Vendor?.NameAr
                }).ToList()
            };
        }).ToList();

        // Filter by distribution status
        if (request.IsDistributed.HasValue)
            result = result.Where(e => e.IsDistributed == request.IsDistributed.Value).ToList();

        return result;
    }
}
