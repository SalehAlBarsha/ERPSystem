using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FiscalYears.Queries;

public class GetFiscalYearsQuery : IRequest<List<FiscalYearDto>>
{
}

public class FiscalYearDto
{
    public int Id { get; set; }
    public string YearName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedBy { get; set; }
    public int? ClosingJournalEntryId { get; set; }
    public int? OpeningJournalEntryId { get; set; }
    public List<FiscalPeriodDto> Periods { get; set; } = new();
}

public class FiscalPeriodDto
{
    public int Id { get; set; }
    public string PeriodName { get; set; } = string.Empty;
    public int PeriodNumber { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; }
}

public class GetFiscalYearsQueryHandler : IRequestHandler<GetFiscalYearsQuery, List<FiscalYearDto>>
{
    private readonly IERPDbContext _context;

    public GetFiscalYearsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<FiscalYearDto>> Handle(GetFiscalYearsQuery request, CancellationToken cancellationToken)
    {
        var years = await _context.FiscalYears
            .AsNoTracking()
            .Include(y => y.Periods)
            .OrderByDescending(y => y.StartDate)
            .ToListAsync(cancellationToken);

        return years.Select(y => new FiscalYearDto
        {
            Id = y.Id,
            YearName = y.YearName,
            StartDate = y.StartDate,
            EndDate = y.EndDate,
            IsClosed = y.IsClosed,
            ClosedAt = y.ClosedAt,
            ClosedBy = y.ClosedBy,
            ClosingJournalEntryId = y.ClosingJournalEntryId,
            OpeningJournalEntryId = y.OpeningJournalEntryId,
            Periods = y.Periods.OrderBy(p => p.PeriodNumber).Select(p => new FiscalPeriodDto
            {
                Id = p.Id,
                PeriodName = p.PeriodName,
                PeriodNumber = p.PeriodNumber,
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                IsClosed = p.IsClosed
            }).ToList()
        }).ToList();
    }
}
