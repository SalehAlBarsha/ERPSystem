using ERPSystem.Application.Accounting.Dashboard.DTOs;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.Dashboard.Queries;

public record GetDashboardStatsQuery : IRequest<DashboardStatsDto>;

public class GetDashboardStatsQueryHandler : IRequestHandler<GetDashboardStatsQuery, DashboardStatsDto>
{
    private readonly IERPDbContext _context;

    public GetDashboardStatsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<DashboardStatsDto> Handle(GetDashboardStatsQuery request, CancellationToken cancellationToken)
    {
        var result = new DashboardStatsDto();
        var currentYear = DateTime.Today.Year;
        var currentMonth = DateTime.Today.Month;

        // 1. Basic Stats
        result.TotalJournalEntries = await _context.JournalEntries.CountAsync(cancellationToken);
        result.DraftEntriesCount = await _context.JournalEntries.CountAsync(e => e.Status == JournalEntryStatus.Draft, cancellationToken);

        // Calculate Revenue and Expenses from posted entries
        var revenueAccounts = await _context.Accounts
            .Where(a => a.AccountType == AccountType.Revenue && !a.IsSummary)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        var expenseAccounts = await _context.Accounts
            .Where(a => a.AccountType == AccountType.Expense && !a.IsSummary)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        var allLines = await _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted && l.JournalEntry.EntryDate.Year == currentYear)
            .ToListAsync(cancellationToken);

        // Revenues: Credit - Debit for Revenue accounts
        var revLines = allLines.Where(l => revenueAccounts.Contains(l.AccountId)).ToList();
        result.TotalRevenues = revLines.Sum(l => l.CreditAmount - l.DebitAmount);

        // Expenses: Debit - Credit for Expense accounts
        var expLines = allLines.Where(l => expenseAccounts.Contains(l.AccountId)).ToList();
        result.TotalExpenses = expLines.Sum(l => l.DebitAmount - l.CreditAmount);

        result.NetProfit = result.TotalRevenues - result.TotalExpenses;

        // 2. Monthly Activities (Last 6 months)
        for (int i = 5; i >= 0; i--)
        {
            var date = DateTime.Today.AddMonths(-i);
            var monthRev = allLines
                .Where(l => l.JournalEntry.EntryDate.Month == date.Month && l.JournalEntry.EntryDate.Year == date.Year && revenueAccounts.Contains(l.AccountId))
                .Sum(l => l.CreditAmount - l.DebitAmount);

            var monthExp = allLines
                .Where(l => l.JournalEntry.EntryDate.Month == date.Month && l.JournalEntry.EntryDate.Year == date.Year && expenseAccounts.Contains(l.AccountId))
                .Sum(l => l.DebitAmount - l.CreditAmount);

            result.MonthlyActivities.Add(new MonthlyActivityDto
            {
                Month = date.ToString("MMM yyyy"),
                Revenue = monthRev > 0 ? monthRev : 0,
                Expense = monthExp > 0 ? monthExp : 0
            });
        }

        // 3. Recent Transactions
        var voucherEntryIds = await _context.Vouchers
            .Where(v => v.JournalEntryId != null)
            .Select(v => v.JournalEntryId)
            .ToListAsync(cancellationToken);

        var recentEntries = await _context.JournalEntries
            .Include(e => e.Lines)
            .Where(e => !voucherEntryIds.Contains(e.Id))
            .OrderByDescending(e => e.EntryDate).ThenByDescending(e => e.Id)
            .Take(5)
            .ToListAsync(cancellationToken);

        foreach (var entry in recentEntries)
        {
            result.RecentTransactions.Add(new RecentTransactionDto
            {
                Id = entry.Id.ToString(),
                Type = "قيد يومي",
                Number = entry.EntryNumber,
                Date = entry.EntryDate,
                Description = entry.Description ?? "",
                Amount = entry.Lines.Sum(l => l.DebitAmount),
                Status = entry.Status == JournalEntryStatus.Posted ? "مرحل" : "مسودة",
                Route = $"/accounting/journal-entries/{entry.Id}"
            });
        }

        var recentVouchers = await _context.Vouchers
            .Include(v => v.JournalEntry)
            .OrderByDescending(v => v.VoucherDate).ThenByDescending(v => v.Id)
            .Take(5)
            .ToListAsync(cancellationToken);

        foreach (var voucher in recentVouchers)
        {
            result.RecentTransactions.Add(new RecentTransactionDto
            {
                Id = voucher.Id.ToString(),
                Type = voucher.VoucherType == VoucherType.Receipt ? "سند قبض" : "سند صرف",
                Number = voucher.VoucherNumber,
                Date = voucher.VoucherDate,
                Description = voucher.Description ?? "",
                Amount = voucher.TotalAmount,
                Status = (voucher.JournalEntry != null && voucher.JournalEntry.Status == JournalEntryStatus.Posted) ? "مرحل" : "مسودة",
                Route = $"/accounting/vouchers/{voucher.Id}"
            });
        }

        result.RecentTransactions = result.RecentTransactions
            .OrderByDescending(t => t.Date)
            .Take(7)
            .ToList();

        // 4. Alerts
        if (result.DraftEntriesCount > 0)
        {
            result.Alerts.Add($"لديك {result.DraftEntriesCount} قيود مسودة بانتظار المراجعة والترحيل.");
        }

        var activeYear = await _context.FiscalYears.FirstOrDefaultAsync(y => !y.IsClosed, cancellationToken);
        if (activeYear != null)
        {
            var daysRemaining = (activeYear.EndDate - DateTime.Today).TotalDays;
            if (daysRemaining <= 30 && daysRemaining >= 0)
            {
                result.Alerts.Add($"السنة المالية الحالية ({activeYear.YearName}) ستنتهي بعد {Math.Ceiling(daysRemaining)} أيام.");
            }
        }
        else
        {
            result.Alerts.Add("لا توجد سنة مالية مفتوحة حالياً، يرجى فتح سنة مالية جديدة.");
        }

        return result;
    }
}
