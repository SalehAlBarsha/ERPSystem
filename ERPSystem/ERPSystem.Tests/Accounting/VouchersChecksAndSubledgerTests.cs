using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Accounting.Vendors;
using ERPSystem.Application.Accounting.Vouchers.Commands;
using ERPSystem.Domain.Accounting.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Accounting;

public class VouchersChecksAndSubledgerTests
{
    [Fact]
    public async Task ReceiptCheckVoucher_ShouldUseChecksUnderCollectionThenClearOrBounce()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var createVoucher = new CreateVoucherCommandHandler(ctx);
        var collectCheck = new CollectCheckVoucherCommandHandler(ctx);
        var bounceCheck = new BounceCheckVoucherCommandHandler(ctx);

        // 1. Receipt Check -> posts to Checks Under Collection (1103) by default
        var v1Id = await createVoucher.Handle(new CreateVoucherCommand
        {
            VoucherType = VoucherType.Receipt,
            VoucherDate = new DateTime(2026, 5, 1),
            TotalAmount = 1000m,
            Description = "استلام شيك من عميل الأمل",
            PaymentMethod = PaymentMethod.Check,
            BankId = 1,
            CheckNumber = "CHK-1001",
            CheckDate = new DateTime(2026, 5, 10),
            CheckBankName = "مصرف التجارة",
            PostEntry = true,
            Lines = new List<CreateVoucherLineCommand>
            {
                new() { AccountId = 1104, CustomerId = 1, Amount = 1000m, Description = "سداد فاتورة" }
            }
        }, CancellationToken.None);

        var v1 = await ctx.Vouchers.Include(v => v.JournalEntry).ThenInclude(j => j!.Lines).FirstAsync(v => v.Id == v1Id);
        v1.CheckStatus.Should().Be(CheckStatus.UnderCollection);
        v1.JournalEntry!.Lines.Should().Contain(l => l.AccountId == 1103 && l.BaseDebitAmount == 1000m);

        var c1 = await ctx.Customers.FindAsync(1);
        c1!.Balance.Should().Be(-1000m); // Customer credited 1000

        // Collect check -> Dr Bank 1102, Cr Checks Under Collection 1103
        var clearJeId = await collectCheck.Handle(new CollectCheckVoucherCommand
        {
            VoucherId = v1Id,
            ClearDate = new DateTime(2026, 5, 12),
            BankId = 1
        }, CancellationToken.None);

        v1 = await ctx.Vouchers.FindAsync(v1Id);
        v1!.CheckStatus.Should().Be(CheckStatus.Collected);
        v1.CheckClearingJournalEntryId.Should().Be(clearJeId);

        // 2. Receipt Check -> Bounce check should reverse customer credit
        var v2Id = await createVoucher.Handle(new CreateVoucherCommand
        {
            VoucherType = VoucherType.Receipt,
            VoucherDate = new DateTime(2026, 5, 2),
            TotalAmount = 500m,
            Description = "شيك مرتجع اختباري",
            PaymentMethod = PaymentMethod.Check,
            BankId = 1,
            CheckNumber = "CHK-1002",
            CheckDate = new DateTime(2026, 5, 5),
            CheckBankName = "مصرف الوحدة",
            PostEntry = true,
            Lines = new List<CreateVoucherLineCommand>
            {
                new() { AccountId = 1104, CustomerId = 1, Amount = 500m }
            }
        }, CancellationToken.None);

        c1 = await ctx.Customers.FindAsync(1);
        c1!.Balance.Should().Be(-1500m);

        await bounceCheck.Handle(new BounceCheckVoucherCommand
        {
            VoucherId = v2Id,
            BounceDate = new DateTime(2026, 5, 6),
            Reason = "عدم كفاية الرصيد"
        }, CancellationToken.None);

        var v2 = await ctx.Vouchers.FindAsync(v2Id);
        v2!.CheckStatus.Should().Be(CheckStatus.Bounced);
        c1 = await ctx.Customers.FindAsync(1);
        c1!.Balance.Should().Be(-1000m); // Reversed the 500 bounced check
    }

    [Fact]
    public async Task VendorAgingBalanceMode_ShouldIsolateByVendorIdOnSharedPayableAccount()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var createJe = new CreateJournalEntryCommandHandler(ctx);
        var postJe = new PostJournalEntryCommandHandler(ctx);

        // Both Vendors 1 and 2 share AccountId = 2101!
        var je1 = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 3, 1),
            Description = "استحقاق مورد الشرق فقط",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1105, DebitAmount = 1000m },
                new() { AccountId = 2101, VendorId = 1, CreditAmount = 1000m }
            }
        }, CancellationToken.None);
        await postJe.Handle(new PostJournalEntryCommand { Id = je1 }, CancellationToken.None);

        var je2 = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 6, 1),
            Description = "استحقاق مورد الغرب فقط",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1105, DebitAmount = 300m },
                new() { AccountId = 2101, VendorId = 2, CreditAmount = 300m }
            }
        }, CancellationToken.None);
        await postJe.Handle(new PostJournalEntryCommand { Id = je2 }, CancellationToken.None);

        // Partial payment 400 to Vendor 1
        var jePay = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 6, 5),
            Description = "دفعة جزئية لمورد الشرق",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 2101, VendorId = 1, DebitAmount = 400m },
                new() { AccountId = 1101, CreditAmount = 400m }
            }
        }, CancellationToken.None);
        await postJe.Handle(new PostJournalEntryCommand { Id = jePay }, CancellationToken.None);

        var agingHandler = new GetVendorAgingQueryHandler(ctx);
        var aging = await agingHandler.Handle(new GetVendorAgingQuery
        {
            AsOfDate = new DateTime(2026, 6, 15),
            Mode = VendorAgingMode.Balance
        }, CancellationToken.None);

        aging.Rows.Should().HaveCount(2);
        var v1Row = aging.Rows.First(r => r.VendorId == 1);
        var v2Row = aging.Rows.First(r => r.VendorId == 2);

        v1Row.Total.Should().Be(600m); // 1000 - 400, NOT corrupted by Vendor 2
        v1Row.Days90.Should().Be(600m); // March 1 -> June 15 = 106 days (91-120 bucket)
        v2Row.Total.Should().Be(300m);
        v2Row.Current.Should().Be(300m); // June 1 -> June 15 = 14 days (0-30 bucket)
    }

    [Fact]
    public async Task CustomerStatement_ShouldEnforceRls_AndDynamicModeShouldComputePostedBalances()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var createJe = new CreateJournalEntryCommandHandler(ctx);
        var postJe = new PostJournalEntryCommandHandler(ctx);

        var jeId = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 4, 1),
            Description = "مبيعات آجلة",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1104, CustomerId = 1, DebitAmount = 750m },
                new() { AccountId = 4101, CreditAmount = 750m }
            }
        }, CancellationToken.None);
        await postJe.Handle(new PostJournalEntryCommand { Id = jeId }, CancellationToken.None);

        // Unauthorized user rejected
        var stmtHandler = new GetCustomerStatementQueryHandler(ctx);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => stmtHandler.Handle(new GetCustomerStatementQuery
        {
            CustomerId = 1,
            FromDate = new DateTime(2026, 1, 1),
            ToDate = new DateTime(2026, 12, 31),
            CurrentUserId = "unauthorized-user"
        }, CancellationToken.None));

        // Switch to DynamicGL and test GetCustomersQuery + RecalculatePartyBalancesCommand
        var settings = await ctx.AccountingSettings.FirstAsync();
        settings.PartyBalanceSource = PartyBalanceSource.DynamicGL;
        await ctx.SaveChangesAsync();

        var custQuery = new GetCustomersQueryHandler(ctx);
        var list = await custQuery.Handle(new GetCustomersQuery(), CancellationToken.None);
        list.First(c => c.Id == 1).Balance.Should().Be(750m);

        var cust1 = await ctx.Customers.FindAsync(1);
        cust1!.Balance = 0m; // simulate out-of-sync stored balance
        await ctx.SaveChangesAsync();

        var recalcHandler = new RecalculatePartyBalancesCommandHandler(ctx);
        var recalcRes = await recalcHandler.Handle(new RecalculatePartyBalancesCommand(), CancellationToken.None);
        recalcRes.CustomersUpdated.Should().Be(1);
        (await ctx.Customers.FindAsync(1))!.Balance.Should().Be(750m);
    }
}
