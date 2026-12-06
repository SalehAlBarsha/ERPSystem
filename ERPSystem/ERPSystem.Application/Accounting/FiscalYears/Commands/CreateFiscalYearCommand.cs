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
        var yearName = request.YearName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(yearName))
            throw new Exception("اسم السنة المالية مطلوب.");

        var startDate = request.StartDate.Date;
        var endDate = request.EndDate.Date;
        if (startDate >= endDate)
            throw new Exception("تاريخ البداية يجب أن يكون أقدم من تاريخ النهاية.");

        if (await _context.FiscalYears.AnyAsync(y => y.YearName == yearName, cancellationToken))
            throw new Exception($"السنة المالية '{yearName}' موجودة مسبقاً.");

        bool overlaps = await _context.FiscalYears.AnyAsync(
            y => y.StartDate.Date <= endDate && y.EndDate.Date >= startDate,
            cancellationToken);
        if (overlaps)
            throw new Exception("تواريخ السنة المالية تتداخل مع سنة مالية موجودة مسبقاً.");

        var normalizedEndDate = endDate.AddDays(1).AddSeconds(-1);

        using var tx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory"
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var year = new FiscalYear
        {
            YearName = yearName,
            StartDate = startDate,
            EndDate = normalizedEndDate,
            IsClosed = false,
            CreatedAt = DateTime.UtcNow
        };

        _context.FiscalYears.Add(year);
        await _context.SaveChangesAsync(cancellationToken);

        // Auto-generate monthly periods covering StartDate..EndDate
        var monthNames = new[] { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
        var cursor = new DateTime(startDate.Year, startDate.Month, 1);
        int periodNum = 1;
        while (cursor <= endDate)
        {
            var monthStart = cursor < startDate ? startDate : cursor;
            var monthEndDay = new DateTime(cursor.Year, cursor.Month, DateTime.DaysInMonth(cursor.Year, cursor.Month));
            var monthEnd = monthEndDay > endDate ? endDate : monthEndDay;

            _context.FiscalPeriods.Add(new FiscalPeriod
            {
                FiscalYearId = year.Id,
                PeriodName = $"{monthNames[cursor.Month - 1]} {cursor.Year}",
                PeriodNumber = periodNum++,
                StartDate = monthStart,
                EndDate = monthEnd.AddDays(1).AddSeconds(-1),
                IsClosed = false,
                CreatedAt = DateTime.UtcNow
            });

            cursor = cursor.AddMonths(1);
        }

        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);

        return year.Id;
    }
}
