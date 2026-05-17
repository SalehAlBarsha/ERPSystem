using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Queries;

public class GetJournalEntriesQuery : IRequest<List<JournalEntryDto>>
{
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
        var entries = await _context.JournalEntries
            .Include(j => j.Lines)
                .ThenInclude(l => l.Account)
            .OrderByDescending(j => j.EntryDate)
            .ThenByDescending(j => j.EntryNumber)
            .ToListAsync(cancellationToken);

        return entries.Select(e => new JournalEntryDto
        {
            Id = e.Id,
            EntryNumber = e.EntryNumber,
            EntryDate = e.EntryDate,
            Description = e.Description,
            Reference = e.Reference,
            Status = e.Status,
            TotalDebit = e.Lines.Sum(l => l.DebitAmount),
            TotalCredit = e.Lines.Sum(l => l.CreditAmount),
            Lines = e.Lines.OrderBy(l => l.LineOrder).Select(l => new JournalEntryLineDto
            {
                Id = l.Id,
                AccountId = l.AccountId,
                AccountCode = l.Account.AccountCode,
                AccountNameAr = l.Account.AccountNameAr,
                DebitAmount = l.DebitAmount,
                CreditAmount = l.CreditAmount,
                Description = l.Description,
                LineOrder = l.LineOrder
            }).ToList()
        }).ToList();
    }
}
