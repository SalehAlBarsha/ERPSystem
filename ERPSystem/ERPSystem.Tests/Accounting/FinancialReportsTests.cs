using ERPSystem.Application.Accounting.AccountStatements;
using ERPSystem.Application.Accounting.FinancialReports;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Domain.Accounting.Enums;
using FluentAssertions;
using Xunit;

namespace ERPSystem.Tests.Accounting;

public class FinancialReportsTests
{
    [Fact]
    public async Task TrialBalanceBalanceSheetIncomeCashFlowEquity_ShouldAllReconcileAndSupportNewStatements()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var createJe = new CreateJournalEntryCommandHandler(ctx);
        var postJe = new PostJournalEntryCommandHandler(ctx);

        // 1. Capital injection 10,000 into Safe
        var je1 = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 1, 5),
            Description = "رأس المال",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 10000m, CostCenterId = 2 },
                new() { AccountId = 3101, CreditAmount = 10000m, CostCenterId = 2 }
            }
        }, CancellationToken.None);
        await postJe.Handle(new PostJournalEntryCommand { Id = je1 }, CancellationToken.None);

        // 2. Credit sale 2,500 (Branch 1 = CC 2) & Admin Expense 500 paid from Safe (Branch 2 = CC 3)
        var je2 = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 10),
            Description = "إيراد مبيعات ومصروف إداري",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1104, CustomerId = 1, DebitAmount = 2500m, CostCenterId = 2 },
                new() { AccountId = 4101, CreditAmount = 2500m, CostCenterId = 2 },
                new() { AccountId = 5201, DebitAmount = 500m, CostCenterId = 3 },
                new() { AccountId = 1101, CreditAmount = 500m, CostCenterId = 3 }
            }
        }, CancellationToken.None);
        await postJe.Handle(new PostJournalEntryCommand { Id = je2 }, CancellationToken.None);

        var from = new DateTime(2026, 1, 1);
        var to = new DateTime(2026, 6, 30);

        // Trial Balance
        var tb = await new GetTrialBalanceQueryHandler(ctx).Handle(new GetTrialBalanceQuery { FromDate = from, ToDate = to }, CancellationToken.None);
        tb.TotalClosingDebit.Should().Be(tb.TotalClosingCredit);
        tb.TotalClosingDebit.Should().Be(12500m);

        // Balance Sheet -> Assets (9500 Safe + 2500 AR = 12000) == Equity (10000 Capital + 2000 Net Income)
        var bs = await new GetBalanceSheetQueryHandler(ctx).Handle(new GetBalanceSheetQuery { ToDate = to }, CancellationToken.None);
        bs.IsBalanced.Should().BeTrue();
        bs.TotalAssets.Should().Be(12000m);
        bs.CurrentPeriodNetIncome.Should().Be(2000m);
        bs.TotalEquity.Should().Be(12000m);

        // Cash Flow -> Net Income 2000 - Increase in AR 2500 + Capital 10000 = 9500 Closing Cash
        var cf = await new GetCashFlowStatementQueryHandler(ctx).Handle(new GetCashFlowStatementQuery { FromDate = from, ToDate = to }, CancellationToken.None);
        cf.NetIncome.Should().Be(2000m);
        cf.ClosingCashBalance.Should().Be(9500m);
        cf.LedgerClosingCashBalance.Should().Be(9500m);

        // Equity Changes -> 10000 + 2000 = 12000
        var eq = await new GetEquityChangesQueryHandler(ctx).Handle(new GetEquityChangesQuery { FromDate = from, ToDate = to }, CancellationToken.None);
        eq.TotalClosingBalance.Should().Be(12000m);

        // Summary Account Statement (كشف حساب إجمالي) under parent Assets (1)
        var summaryStmt = await new GetSummaryAccountStatementQueryHandler(ctx).Handle(new GetSummaryAccountStatementQuery
        {
            ParentAccountId = 1,
            FromDate = from,
            ToDate = to
        }, CancellationToken.None);
        summaryStmt.Rows.Should().Contain(r => r.AccountId == 1101 && r.ClosingBalance == 9500m);
        summaryStmt.Rows.Should().Contain(r => r.AccountId == 1104 && r.ClosingBalance == 2500m);

        // Multi-Account Cost Center Statement (كشف حساب مركز تكلفة لعدة حسابات)
        var ccStmt = await new GetMultiAccountCostCenterStatementQueryHandler(ctx).Handle(new GetMultiAccountCostCenterStatementQuery
        {
            CostCenterId = 1, // Root CC including children 2 & 3
            IncludeChildCostCenters = true,
            AccountIds = new List<int> { 4101, 5201 },
            FromDate = from,
            ToDate = to
        }, CancellationToken.None);
        ccStmt.AccountSummaries.Should().HaveCount(2);
        ccStmt.Lines.Should().HaveCount(2);
        ccStmt.TotalDebit.Should().Be(500m);
        ccStmt.TotalCredit.Should().Be(2500m);

        // Income Statement unmapped warning when configured with only 4101
        var settings = ctx.AccountingSettings.First();
        settings.IncomeStatementRevenueAccounts = "4101";
        await ctx.SaveChangesAsync();

        var isRes = await new GetIncomeStatementQueryHandler(ctx).Handle(new GetIncomeStatementQuery { FromDate = from, ToDate = to }, CancellationToken.None);
        isRes.IsConfigured.Should().BeTrue();
        isRes.UnmappedActiveAccounts.Should().Contain(s => s.Contains("5201"));
    }
}
