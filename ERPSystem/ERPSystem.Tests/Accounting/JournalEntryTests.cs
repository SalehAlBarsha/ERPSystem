using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Domain.Accounting.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Accounting;

public class JournalEntryTests
{
    [Fact]
    public async Task CreatePostAndUnpostJournalEntry_MultiCurrency_ShouldCalculateBaseAmountsAndEnforceLifecycle()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var createHandler = new CreateJournalEntryCommandHandler(ctx);

        var entryId = await createHandler.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 10),
            Description = "قيد بعملة أجنبية",
            CurrencyId = 2,
            ExchangeRate = 4.85m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1104, CustomerId = 1, DebitAmount = 100m, CostCenterId = 2, Description = "ذمم عميل" },
                new() { AccountId = 4101, CreditAmount = 100m, CostCenterId = 2, Description = "إيراد" }
            }
        }, CancellationToken.None);

        var entry = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == entryId);
        entry.Status.Should().Be(JournalEntryStatus.Draft);
        entry.Lines.First(l => l.AccountId == 1104).BaseDebitAmount.Should().Be(485m);
        entry.Lines.First(l => l.AccountId == 4101).BaseCreditAmount.Should().Be(485m);

        // Post -> updates Customer.Balance & CustomerLedger
        var postHandler = new PostJournalEntryCommandHandler(ctx);
        await postHandler.Handle(new PostJournalEntryCommand { Id = entryId }, CancellationToken.None);

        var customer = await ctx.Customers.FindAsync(1);
        customer!.Balance.Should().Be(485m);
        (await ctx.CustomerLedgers.CountAsync(cl => cl.CustomerId == 1)).Should().Be(1);

        // Re-post should fail
        await Assert.ThrowsAsync<Exception>(() =>
            postHandler.Handle(new PostJournalEntryCommand { Id = entryId }, CancellationToken.None));

        // Update while posted and AllowEditPostedEntries == false should fail
        var updateHandler = new UpdateJournalEntryCommandHandler(ctx);
        await Assert.ThrowsAsync<Exception>(() => updateHandler.Handle(new UpdateJournalEntryCommand
        {
            Id = entryId,
            EntryDate = new DateTime(2026, 5, 10),
            Description = "تعديل غير مسموح",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1104, DebitAmount = 50m },
                new() { AccountId = 4101, CreditAmount = 50m }
            }
        }, CancellationToken.None));

        // Unpost -> reverses Customer.Balance back to 0
        var unpostHandler = new UnpostJournalEntryCommandHandler(ctx);
        await unpostHandler.Handle(new UnpostJournalEntryCommand { Id = entryId }, CancellationToken.None);

        customer = await ctx.Customers.FindAsync(1);
        customer!.Balance.Should().Be(0m);
        entry = await ctx.JournalEntries.FindAsync(entryId);
        entry!.Status.Should().Be(JournalEntryStatus.Draft);
    }

    [Fact]
    public async Task CreateJournalEntry_ShouldRejectInvalidSummaryInactiveParentCCUnbalancedOrClosedPeriod()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var handler = new CreateJournalEntryCommandHandler(ctx);

        // Unbalanced
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 10),
            Description = "غير متوازن",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 100m },
                new() { AccountId = 4101, CreditAmount = 90m }
            }
        }, CancellationToken.None));

        // Summary Account
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 10),
            Description = "حساب تجميعي",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1, DebitAmount = 100m },
                new() { AccountId = 4101, CreditAmount = 100m }
            }
        }, CancellationToken.None));

        // Inactive Account
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 10),
            Description = "حساب غير نشط",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 5202, DebitAmount = 100m },
                new() { AccountId = 1101, CreditAmount = 100m }
            }
        }, CancellationToken.None));

        // Parent CostCenter (Id=1 has children 2 and 3)
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 10),
            Description = "مركز تكلفة رئيسي",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 5201, DebitAmount = 100m, CostCenterId = 1 },
                new() { AccountId = 1101, CreditAmount = 100m }
            }
        }, CancellationToken.None));

        // Closed Fiscal Period
        var q1 = await ctx.FiscalPeriods.FindAsync(2);
        q1!.IsClosed = true;
        await ctx.SaveChangesAsync();

        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 2, 15),
            Description = "في فترة مغلقة",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 100m },
                new() { AccountId = 4101, CreditAmount = 100m }
            }
        }, CancellationToken.None));
    }
}
