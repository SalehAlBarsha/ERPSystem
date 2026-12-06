using ERPSystem.Application.Accounting.Accounts.Commands;
using ERPSystem.Application.Accounting.FiscalYears.Commands;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Domain.Accounting.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Accounting;

public class ChartOfAccountsAndFiscalYearTests
{
    [Fact]
    public async Task DeleteAccount_ShouldBlockParentOrAccountWithJournalLines()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var deleteHandler = new DeleteAccountCommandHandler(ctx);

        // Parent account 1 has children -> blocked
        await Assert.ThrowsAsync<Exception>(() => deleteHandler.Handle(new DeleteAccountCommand { Id = 1 }, CancellationToken.None));

        // Used leaf account -> blocked
        var createJe = new CreateJournalEntryCommandHandler(ctx);
        await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 4, 5),
            Description = "اختبار منع الحذف",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 50m },
                new() { AccountId = 4101, CreditAmount = 50m }
            }
        }, CancellationToken.None);

        await Assert.ThrowsAsync<Exception>(() => deleteHandler.Handle(new DeleteAccountCommand { Id = 1101 }, CancellationToken.None));
    }

    [Fact]
    public async Task CloseFiscalYear_ShouldBlockIfDraftsExist_AndGenerateClosingAndCarryForwardWhenClean()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var createJe = new CreateJournalEntryCommandHandler(ctx);
        var postJe = new PostJournalEntryCommandHandler(ctx);

        // Record capital 5000 & revenue 1200 & expense 400 in 2025
        var capId = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2025, 1, 10),
            Description = "إيداع رأس مال",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 5000m },
                new() { AccountId = 3101, CreditAmount = 5000m }
            }
        }, CancellationToken.None);
        await postJe.Handle(new PostJournalEntryCommand { Id = capId }, CancellationToken.None);

        var pnlId = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2025, 6, 15),
            Description = "مبيعات ومصاريف 2025",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 1200m },
                new() { AccountId = 4101, CreditAmount = 1200m },
                new() { AccountId = 5201, DebitAmount = 400m },
                new() { AccountId = 1101, CreditAmount = 400m }
            }
        }, CancellationToken.None);

        var closeYearHandler = new CloseFiscalYearCommandHandler(ctx);

        // Draft entry blocks fiscal year closing
        await Assert.ThrowsAsync<Exception>(() => closeYearHandler.Handle(new CloseFiscalYearCommand
        {
            FiscalYearId = 1,
            RetainedEarningsAccountId = 3102,
            CarryForwardBalances = true
        }, CancellationToken.None));

        // Post the draft entry, then close 2025
        await postJe.Handle(new PostJournalEntryCommand { Id = pnlId }, CancellationToken.None);

        var closingJeId = await closeYearHandler.Handle(new CloseFiscalYearCommand
        {
            FiscalYearId = 1,
            RetainedEarningsAccountId = 3102,
            CarryForwardBalances = true
        }, CancellationToken.None);

        closingJeId.Should().NotBeNull();
        var closingJe = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == closingJeId!.Value);
        closingJe.Status.Should().Be(JournalEntryStatus.Posted);

        // Net profit = 1200 - 400 = 800 credited to Retained Earnings 3102
        closingJe.Lines.First(l => l.AccountId == 3102).BaseCreditAmount.Should().Be(800m);

        var fy2025 = await ctx.FiscalYears.FindAsync(1);
        fy2025!.IsClosed.Should().BeTrue();
        fy2025.ClosingJournalEntryId.Should().Be(closingJeId);

        // Carry-forward rows written to FY 2026 Opening Balances: Safe 5800, Capital 5000, Retained Earnings 800
        var fy2026Obs = await ctx.FiscalYearOpeningBalances.Where(ob => ob.FiscalYearId == 2).ToListAsync();
        fy2026Obs.First(o => o.AccountId == 1101).DebitBalance.Should().Be(5800m);
        fy2026Obs.First(o => o.AccountId == 3101).CreditBalance.Should().Be(5000m);
        fy2026Obs.First(o => o.AccountId == 3102).CreditBalance.Should().Be(800m);
    }
}
