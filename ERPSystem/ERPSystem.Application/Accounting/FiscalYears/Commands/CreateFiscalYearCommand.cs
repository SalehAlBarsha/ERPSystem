using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FiscalYears.Commands;

public class CreateFiscalYearCommand : IRequest<int>
{
    public string YearName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public class CreateFiscalYearCommandHandler : IRequestHandler<CreateFiscalYearCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateFiscalYearCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateFiscalYearCommand request, CancellationToken cancellationToken)
    {
        if (await _context.FiscalYears.AnyAsync(y => y.YearName == request.YearName, cancellationToken))
            throw new Exception($"السنة المالية '{request.YearName}' موجودة مسبقاً.");

        var year = new FiscalYear
        {
            YearName = request.YearName,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            IsClosed = false,
            CreatedAt = DateTime.UtcNow
        };

        _context.FiscalYears.Add(year);
        await _context.SaveChangesAsync(cancellationToken);

        // Auto-generate 12 monthly periods
        var monthNames = new[] { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
        int startMonth = request.StartDate.Month;
        int startYear = request.StartDate.Year;

        for (int i = 0; i < 12; i++)
        {
            int m = ((startMonth - 1 + i) % 12) + 1;
            int y = startYear + ((startMonth - 1 + i) / 12);

            _context.FiscalPeriods.Add(new FiscalPeriod
            {
                FiscalYearId = year.Id,
                PeriodName = $"{monthNames[m - 1]} {y}",
                PeriodNumber = i + 1,
                StartDate = new DateTime(y, m, 1),
                EndDate = new DateTime(y, m, DateTime.DaysInMonth(y, m)),
                IsClosed = false,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return year.Id;
    }
}
