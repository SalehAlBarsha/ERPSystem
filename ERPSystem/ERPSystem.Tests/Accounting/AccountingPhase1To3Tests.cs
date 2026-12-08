using ERPSystem.Application.Accounting.Attachments;
using ERPSystem.Application.Accounting.Banks;
using ERPSystem.Application.Accounting.Budgets;
using ERPSystem.Application.Accounting.Currencies;
using ERPSystem.Application.Accounting.FinancialReports;
using ERPSystem.Application.Accounting.FiscalYears.Commands;
using ERPSystem.Application.Accounting.FixedAssets;
using ERPSystem.Application.Accounting.JournalEntries;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Accounting.Vouchers.Commands;
using ERPSystem.Application.Procurement.PurchaseInvoices;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.System.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Accounting;

public class AccountingPhase1To3Tests
{
    [Fact]
    public async Task FiscalYearTableMode_ShouldExcludeOpeningJournalEntryFromDoubleCounting_AndTrialBalanceFlagsUnbalancedAccountField()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        // Part A: Unbalanced AccountField opening balance flags warning
        var safeAcc = await ctx.Accounts.FindAsync(1101);
        safeAcc!.OpeningBalance = 500m;
        await ctx.SaveChangesAsync();

        var tbHandler = new GetTrialBalanceQueryHandler(ctx);
        var tbUnbalanced = await tbHandler.Handle(new GetTrialBalanceQuery
        {
            FromDate = new DateTime(2026, 1, 1),
            ToDate = new DateTime(2026, 12, 31)
        }, CancellationToken.None);

        tbUnbalanced.HasUnbalancedOpeningBalances.Should().BeTrue();
        tbUnbalanced.OpeningDifference.Should().Be(500m);

        // Part B: FiscalYearTable mode with linked OpeningJournalEntryId must NOT double-count
        var settings = await ctx.AccountingSettings.FirstAsync();
        settings.OpeningBalanceMode = OpeningBalanceMode.FiscalYearTable;
        safeAcc.OpeningBalance = 0m;

        var openJe = new JournalEntry
        {
            EntryNumber = "JE-2026-OPEN",
            EntryDate = new DateTime(2026, 1, 1),
            Description = "قيد افتتاحي",
            Status = JournalEntryStatus.Posted,
            CurrencyId = 1,
            ExchangeRate = 1m,
            FiscalPeriodId = 2,
            Lines = new List<JournalEntryLine>
            {
                new() { AccountId = 1101, DebitAmount = 1000m, BaseDebitAmount = 1000m, LineOrder = 1 },
                new() { AccountId = 3101, CreditAmount = 1000m, BaseCreditAmount = 1000m, LineOrder = 2 }
            }
        };
        ctx.JournalEntries.Add(openJe);
        await ctx.SaveChangesAsync();

        var fy2026 = await ctx.FiscalYears.FindAsync(2);
        fy2026!.OpeningJournalEntryId = openJe.Id;
        ctx.FiscalYearOpeningBalances.AddRange(
            new FiscalYearOpeningBalance { FiscalYearId = 2, AccountId = 1101, DebitBalance = 1000m, CreditBalance = 0m },
            new FiscalYearOpeningBalance { FiscalYearId = 2, AccountId = 3101, DebitBalance = 0m, CreditBalance = 1000m }
        );
        await ctx.SaveChangesAsync();

        var tb = await tbHandler.Handle(new GetTrialBalanceQuery
        {
            FromDate = new DateTime(2026, 1, 1),
            ToDate = new DateTime(2026, 12, 31)
        }, CancellationToken.None);

        var safeLine = tb.Lines.First(l => l.AccountId == 1101);
        safeLine.OpeningDebit.Should().Be(1000m);
        safeLine.PeriodDebit.Should().Be(0m);
        safeLine.ClosingDebit.Should().Be(1000m); // Must be 1000, not 2000
    }

    [Fact]
    public async Task CashFlow_Ias7_ShouldAddBackNonCashDepreciationInOperatingActivities()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        var accumDep = new Account
        {
            Id = 1209,
            AccountCode = "1209",
            AccountNameAr = "مجمع إهلاك المعدات",
            ParentAccountId = 1,
            AccountType = AccountType.Asset,
            AccountNature = AccountNature.Credit,
            CashFlowCategory = CashFlowCategory.NonCashOperatingAdjustment,
            Level = 2,
            IsSummary = false,
            IsActive = true
        };
        ctx.Accounts.Add(accumDep);
        ctx.JournalEntries.Add(new JournalEntry
        {
            EntryNumber = "JE-DEP-1",
            EntryDate = new DateTime(2026, 3, 31),
            Description = "إهلاك الربع الأول",
            Status = JournalEntryStatus.Posted,
            CurrencyId = 1,
            ExchangeRate = 1m,
            FiscalPeriodId = 2,
            Lines = new List<JournalEntryLine>
            {
                new() { AccountId = 5201, DebitAmount = 200m, BaseDebitAmount = 200m, LineOrder = 1 },
                new() { AccountId = 1209, CreditAmount = 200m, BaseCreditAmount = 200m, LineOrder = 2 }
            }
        });
        await ctx.SaveChangesAsync();

        var cf = await new GetCashFlowStatementQueryHandler(ctx).Handle(new GetCashFlowStatementQuery
        {
            FromDate = new DateTime(2026, 1, 1),
            ToDate = new DateTime(2026, 12, 31)
        }, CancellationToken.None);

        cf.NetIncome.Should().Be(-200m);
        cf.OperatingActivities.Items.First(i => i.AccountCode == "1209").Amount.Should().Be(200m);
        cf.OperatingActivities.Total.Should().Be(0m); // -200 loss + 200 non-cash depreciation add-back
        cf.InvestingActivities.Total.Should().Be(0m);
        cf.FinancingActivities.Total.Should().Be(0m);
        cf.NetCashFlow.Should().Be(0m);
    }

    [Fact]
    public async Task MultiYearClosingAndReopenGuard_ShouldCarryForwardCleanlyAndBlockPriorReopen()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        // Transaction in 2025: Cash +1000 / Revenue +1000
        var createJe = new CreateJournalEntryCommandHandler(ctx);
        var je2025Id = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2025, 6, 1),
            Description = "إيراد 2025",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 1000m },
                new() { AccountId = 4101, CreditAmount = 1000m }
            }
        }, CancellationToken.None);
        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = je2025Id }, CancellationToken.None);

        var closeHandler = new CloseFiscalYearCommandHandler(ctx);
        await closeHandler.Handle(new CloseFiscalYearCommand
        {
            FiscalYearId = 1,
            RetainedEarningsAccountId = 3102,
            CarryForwardBalances = true
        }, CancellationToken.None);

        // Transaction in 2026: Cash +500 / Revenue +500
        var je2026Id = await createJe.Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 4, 15),
            Description = "إيراد 2026",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 500m },
                new() { AccountId = 4101, CreditAmount = 500m }
            }
        }, CancellationToken.None);
        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = je2026Id }, CancellationToken.None);

        await closeHandler.Handle(new CloseFiscalYearCommand
        {
            FiscalYearId = 2,
            RetainedEarningsAccountId = 3102
        }, CancellationToken.None);

        // Reopen 2025 must fail because 2026 is closed
        var reopenHandler = new ReopenFiscalYearCommandHandler(ctx);
        await Assert.ThrowsAsync<Exception>(() =>
            reopenHandler.Handle(new ReopenFiscalYearCommand { FiscalYearId = 1 }, CancellationToken.None));

        // Reopen 2026 succeeds, then reopen 2025 succeeds
        await reopenHandler.Handle(new ReopenFiscalYearCommand { FiscalYearId = 2 }, CancellationToken.None);
        await reopenHandler.Handle(new ReopenFiscalYearCommand { FiscalYearId = 1 }, CancellationToken.None);
        (await ctx.FiscalYears.FindAsync(1))!.IsClosed.Should().BeFalse();
    }

    [Fact]
    public async Task ReverseJournalEntry_ShouldCreateMirrorReversalAndSyncCustomerBalance()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var jeId = await new CreateJournalEntryCommandHandler(ctx).Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 5),
            Description = "قيد يرحل ويعكس",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1104, CustomerId = 1, DebitAmount = 300m },
                new() { AccountId = 4101, CreditAmount = 300m }
            }
        }, CancellationToken.None);

        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = jeId }, CancellationToken.None);
        (await ctx.Customers.FindAsync(1))!.Balance.Should().Be(300m);

        var revId = await new ReverseJournalEntryCommandHandler(ctx).Handle(new ReverseJournalEntryCommand
        {
            Id = jeId,
            ReversalDate = new DateTime(2026, 5, 6),
            Notes = "خطأ إدخال"
        }, CancellationToken.None);

        var rev = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == revId);
        rev.IsReversal.Should().BeTrue();
        rev.ReversedFromEntryId.Should().Be(jeId);
        rev.Status.Should().Be(JournalEntryStatus.Posted);
        rev.Lines.First(l => l.AccountId == 1104).CreditAmount.Should().Be(300m);
        (await ctx.Customers.FindAsync(1))!.Balance.Should().Be(0m);
    }

    [Fact]
    public async Task MultiCurrencyVoucher_FxRevaluation_AndSubledgerReconciliation_ShouldWorkEndToEnd()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        var fxGain = new Account { Id = 4109, AccountCode = "4109", AccountNameAr = "أرباح فروق عملة", ParentAccountId = 40, AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true };
        var fxLoss = new Account { Id = 5209, AccountCode = "5209", AccountNameAr = "خسائر فروق عملة", ParentAccountId = 50, AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = true };
        ctx.Accounts.AddRange(fxGain, fxLoss);

        var settings = await ctx.AccountingSettings.FirstAsync();
        settings.FxGainAccountId = 4109;
        settings.FxLossAccountId = 5209;
        await ctx.SaveChangesAsync();

        // Create Receipt Voucher in USD (100 USD @ 4.85 = 485 LYD)
        var voucherId = await new CreateVoucherCommandHandler(ctx).Handle(new CreateVoucherCommand
        {
            VoucherType = VoucherType.Receipt,
            VoucherDate = new DateTime(2026, 5, 1),
            PaymentMethod = PaymentMethod.Safe,
            AccountId = 1101,
            SafeId = 1,
            CurrencyId = 2,
            ExchangeRate = 4.85m,
            TotalAmount = 100m,
            Description = "قبض بالعملة الأجنبية",
            PostEntry = true,
            Lines = new List<CreateVoucherLineCommand>
            {
                new() { AccountId = 1104, CustomerId = 1, Amount = 100m, Description = "سداد عميل دولار" }
            }
        }, CancellationToken.None);

        var v = await ctx.Vouchers.Include(x => x.JournalEntry!).ThenInclude(j => j.Lines).FirstAsync(x => x.Id == voucherId);
        v.ExchangeRate.Should().Be(4.85m);
        v.JournalEntry!.Lines.Sum(l => l.BaseDebitAmount).Should().Be(485m);

        // Increase USD rate from 4.85 to 5.00 -> Safe (+100 USD) gains +15 LYD, Customer AR (-100 USD) has -15 LYD offset -> Net FX = 0, both accounts revalued by 15!
        var usd = await ctx.Currencies.FindAsync(2);
        usd!.ExchangeRate = 5.00m;
        await ctx.SaveChangesAsync();

        var revalHandler = new RevalueForeignCurrenciesCommandHandler(ctx);
        var revalRes = await revalHandler.Handle(new RevalueForeignCurrenciesCommand
        {
            AsOfDate = new DateTime(2026, 5, 31),
            PostEntry = true
        }, CancellationToken.None);

        revalRes.JournalEntryIds.Should().HaveCount(1);
        revalRes.Items.Should().HaveCount(2);

        // Second run at same rate must be idempotent (0 new adjustments)
        var revalRes2 = await revalHandler.Handle(new RevalueForeignCurrenciesCommand
        {
            AsOfDate = new DateTime(2026, 5, 31),
            PostEntry = true
        }, CancellationToken.None);
        revalRes2.JournalEntryIds.Should().BeEmpty();

        // Add direct unlinked JE on AR control 1104 -> Subledger reconciliation detects unlinked control variance
        await new CreateJournalEntryCommandHandler(ctx).Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 5, 15),
            Description = "قيد مباشر بدون عميل",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1104, DebitAmount = 250m },
                new() { AccountId = 4101, CreditAmount = 250m }
            }
        }, CancellationToken.None);
        var unlinkedJe = await ctx.JournalEntries.OrderByDescending(j => j.Id).FirstAsync();
        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = unlinkedJe.Id }, CancellationToken.None);

        var rec = await new GetSubledgerReconciliationQueryHandler(ctx).Handle(new GetSubledgerReconciliationQuery
        {
            AsOfDate = new DateTime(2026, 5, 31),
            OnlyDiscrepancies = true
        }, CancellationToken.None);

        rec.CustomerControlVariance.Should().Be(250m);
        rec.UnlinkedControlLines.Should().Contain(x => x.JournalEntryId == unlinkedJe.Id);
    }

    [Fact]
    public async Task PurchaseInvoice_VatReturn_AndVoucherAllocation_ShouldIntegrateEndToEnd()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        var taxAcc = new Account { Id = 2109, AccountCode = "2109", AccountNameAr = "ضريبة القيمة المضافة", ParentAccountId = 20, AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true };
        ctx.Accounts.Add(taxAcc);
        ctx.SystemSettings.Add(new SystemSetting { Key = "PurchaseTaxAccountId", Value = "2109", Group = "Accounting" });
        ctx.SystemSettings.Add(new SystemSetting { Key = "TaxAccountId", Value = "2109", Group = "Accounting" });

        var branch = new Branch { Id = 1, Code = "BR1", NameAr = "الفرع الرئيسي", NameEn = "Main", IsActive = true, TaxAccountId = 2109 };
        var wh = new Warehouse { Id = 1, Code = "WH1", NameAr = "المستودع الرئيسي", NameEn = "Main WH", IsActive = true, InventoryAccountId = 1105 };
        var uom = new UnitOfMeasure { Id = 1, Code = "PCS", NameAr = "قطعة", NameEn = "Piece", IsActive = true };
        ctx.Branches.Add(branch);
        ctx.Warehouses.Add(wh);
        ctx.UnitsOfMeasure.Add(uom);
        await ctx.SaveChangesAsync();

        var item = new Item
        {
            Id = 1,
            ItemCode = "ITM-001",
            NameAr = "صنف اختبار",
            NameEn = "Test Item",
            ItemType = ItemType.FinishedProduct,
            PrimaryUOMId = 1,
            IsActive = true
        };
        ctx.Items.Add(item);
        await ctx.SaveChangesAsync();

        // Create & Post Credit Purchase Invoice (10 * 50 = 500 + 15% tax 75 = 575)
        var invId = await new CreatePurchaseInvoiceCommandHandler(ctx).Handle(new CreatePurchaseInvoiceCommand
        {
            InvoiceType = PurchaseInvoiceType.Credit,
            InvoiceDate = new DateTime(2026, 6, 1),
            VendorId = 1,
            BranchId = 1,
            WarehouseId = 1,
            CurrencyId = 1,
            ExchangeRate = 1m,
            PostImmediately = true,
            Lines = new List<PurchaseInvoiceLineInput>
            {
                new() { ItemId = 1, Quantity = 10m, UnitPrice = 50m, TaxPercentage = 15m }
            }
        }, CancellationToken.None);

        var inv = await ctx.PurchaseInvoices.FindAsync(invId);
        inv!.Status.Should().Be(PurchaseInvoiceStatus.Posted);
        inv.TotalAmount.Should().Be(575m);
        inv.RemainingAmount.Should().Be(575m);

        var stockBal = await ctx.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 1 && b.WarehouseId == 1);
        stockBal.Quantity.Should().Be(10m);
        stockBal.AverageCost.Should().Be(50m);
        (await ctx.Vendors.FindAsync(1))!.Balance.Should().Be(575m);

        // VAT Return reports Input VAT = 75
        var vat = await new GetVatReturnQueryHandler(ctx).Handle(new GetVatReturnQuery
        {
            FromDate = new DateTime(2026, 6, 1),
            ToDate = new DateTime(2026, 6, 30)
        }, CancellationToken.None);
        vat.TotalInputTaxable.Should().Be(500m);
        vat.TotalInputVat.Should().Be(75m);

        // Payment Voucher allocated 200 against PurchaseInvoice (saved Draft, then posted via PostJournalEntryCommand!)
        var payVoucherId = await new CreateVoucherCommandHandler(ctx).Handle(new CreateVoucherCommand
        {
            VoucherType = VoucherType.Payment,
            VoucherDate = new DateTime(2026, 6, 5),
            PaymentMethod = PaymentMethod.Safe,
            AccountId = 1101,
            SafeId = 1,
            TotalAmount = 200m,
            Description = "دفعة من فاتورة المشتريات",
            PostEntry = false,
            Lines = new List<CreateVoucherLineCommand>
            {
                new() { AccountId = 2101, VendorId = 1, Amount = 200m }
            },
            Allocations = new List<VoucherAllocationInput>
            {
                new() { PurchaseInvoiceId = invId, AllocatedAmount = 200m }
            }
        }, CancellationToken.None);

        var payVoucher = await ctx.Vouchers.FindAsync(payVoucherId);
        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = payVoucher!.JournalEntryId!.Value }, CancellationToken.None);

        inv = await ctx.PurchaseInvoices.FindAsync(invId);
        inv!.PaidAmount.Should().Be(200m);
        inv.RemainingAmount.Should().Be(375m);
        (await ctx.Vendors.FindAsync(1))!.Balance.Should().Be(375m);
    }

    [Fact]
    public async Task Phase3Modules_BankRecon_FixedAssets_Budgets_And_Recurring_ShouldWork()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        // 1. Bank Reconciliation
        var bankJeId = await new CreateJournalEntryCommandHandler(ctx).Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 7, 10),
            Description = "إيداع بنكي",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1102, DebitAmount = 1000m },
                new() { AccountId = 4101, CreditAmount = 1000m }
            }
        }, CancellationToken.None);
        await new PostJournalEntryCommandHandler(ctx).Handle(new PostJournalEntryCommand { Id = bankJeId }, CancellationToken.None);

        var recId = await new CreateBankReconciliationCommandHandler(ctx).Handle(new CreateBankReconciliationCommand
        {
            BankId = 1,
            StatementDate = new DateTime(2026, 7, 31),
            StatementEndingBalance = 980m
        }, CancellationToken.None);

        var recDto = await new GetBankReconciliationByIdQueryHandler(ctx).Handle(new GetBankReconciliationByIdQuery { Id = recId }, CancellationToken.None);
        await new UpdateBankReconciliationCommandHandler(ctx).Handle(new UpdateBankReconciliationCommand
        {
            Id = recId,
            StatementEndingBalance = 980m,
            BankChargesAmount = 20m,
            ClearedLineIds = recDto.Lines.Select(l => l.Id).ToList()
        }, CancellationToken.None);
        await new FinalizeBankReconciliationCommandHandler(ctx).Handle(new FinalizeBankReconciliationCommand
        {
            Id = recId,
            BankChargesAccountId = 5201
        }, CancellationToken.None);

        var finalizedRec = await ctx.BankReconciliations.FindAsync(recId);
        finalizedRec!.Status.Should().Be(BankReconciliationStatus.Reconciled);
        finalizedRec.AdjustmentJournalEntryId.Should().NotBeNull();

        // 2. Fixed Assets & Monthly Depreciation
        var accumAcc = new Account { Id = 1208, AccountCode = "1208", AccountNameAr = "مجمع إهلاك", ParentAccountId = 1, AccountType = AccountType.Asset, AccountNature = AccountNature.Credit, CashFlowCategory = CashFlowCategory.NonCashOperatingAdjustment, Level = 2, IsSummary = false, IsActive = true };
        ctx.Accounts.Add(accumAcc);
        await ctx.SaveChangesAsync();

        var catId = await new CreateFixedAssetCategoryCommandHandler(ctx).Handle(new CreateFixedAssetCategoryCommand
        {
            Code = "EQP",
            NameAr = "معدات",
            AssetAccountId = 1201,
            AccumulatedDepreciationAccountId = 1208,
            DepreciationExpenseAccountId = 5201,
            DefaultUsefulLifeMonths = 12
        }, CancellationToken.None);

        var assetId = await new CreateFixedAssetCommandHandler(ctx).Handle(new CreateFixedAssetCommand
        {
            AssetCode = "AST-001",
            NameAr = "جهاز خادم",
            CategoryId = catId,
            PurchaseDate = new DateTime(2026, 7, 1),
            PurchaseCost = 12000m,
            SalvageValue = 0m,
            UsefulLifeMonths = 12
        }, CancellationToken.None);

        var depRun = await new RunMonthlyDepreciationCommandHandler(ctx).Handle(new RunMonthlyDepreciationCommand { Year = 2026, Month = 7, PostEntry = true }, CancellationToken.None);
        depRun.AssetsDepreciatedCount.Should().Be(1);
        depRun.TotalDepreciationAmount.Should().Be(1000m);

        var asset = await ctx.FixedAssets.FindAsync(assetId);
        asset!.AccumulatedDepreciation.Should().Be(1000m);

        // Running same month again does not duplicate
        var depRunDup = await new RunMonthlyDepreciationCommandHandler(ctx).Handle(new RunMonthlyDepreciationCommand { Year = 2026, Month = 7, PostEntry = true }, CancellationToken.None);
        depRunDup.AssetsDepreciatedCount.Should().Be(0);

        // 3. Budgets & Variance (actual Admin Expense posted so far = 20 (bank charge) + 1000 (depreciation) = 1020)
        var budgetId = await new CreateBudgetCommandHandler(ctx).Handle(new CreateBudgetCommand
        {
            Name = "موازنة 2026",
            FiscalYearId = 2,
            ApproveImmediately = true,
            Lines = new List<BudgetLineInput>
            {
                new() { AccountId = 5201, PeriodMonth = 0, AllocatedAmount = 1500m }
            }
        }, CancellationToken.None);

        var variance = await new GetBudgetVarianceQueryHandler(ctx).Handle(new GetBudgetVarianceQuery { BudgetId = budgetId }, CancellationToken.None);
        variance.TotalBudgeted.Should().Be(1500m);
        variance.TotalActual.Should().Be(1020m);
        variance.TotalVariance.Should().Be(480m);

        // 4. Recurring Journals
        var tplId = await new CreateRecurringJournalTemplateCommandHandler(ctx).Handle(new CreateRecurringJournalTemplateCommand
        {
            TemplateName = "إيجار شهري",
            Description = "إثبات مصروف الإيجار الشهري",
            Frequency = RecurringFrequency.Monthly,
            StartDate = new DateTime(2026, 8, 1),
            AutoPost = true,
            Lines = new List<RecurringTemplateLineInput>
            {
                new() { AccountId = 5201, DebitAmount = 500m },
                new() { AccountId = 1101, CreditAmount = 500m }
            }
        }, CancellationToken.None);

        var recRun = await new RunRecurringJournalsCommandHandler(ctx).Handle(new RunRecurringJournalsCommand { AsOfDate = new DateTime(2026, 8, 5) }, CancellationToken.None);
        recRun.GeneratedCount.Should().Be(1);
        var tpl = await ctx.RecurringJournalTemplates.FindAsync(tplId);
        tpl!.NextRunDate.Should().Be(new DateTime(2026, 9, 1));
    }

    [Fact]
    public async Task AccountingAttachments_CrudAndCleanup_ShouldWorkForJournalEntriesAndVouchers()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        var jeId = await new CreateJournalEntryCommandHandler(ctx).Handle(new CreateJournalEntryCommand
        {
            EntryDate = new DateTime(2026, 9, 1),
            Description = "قيد مع مرفق",
            CurrencyId = 1,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLineInput>
            {
                new() { AccountId = 1101, DebitAmount = 100m },
                new() { AccountId = 4101, CreditAmount = 100m }
            }
        }, CancellationToken.None);

        var createAtt = new CreateAccountingAttachmentCommandHandler(ctx);
        var att = await createAtt.Handle(new CreateAccountingAttachmentCommand
        {
            JournalEntryId = jeId,
            FileName = "invoice.pdf",
            StoredFileName = "att-123.pdf",
            ContentType = "application/pdf",
            FileSizeBytes = 2048,
            Notes = "فاتورة مؤيدة"
        }, CancellationToken.None);

        att.Id.Should().BeGreaterThan(0);

        var list = await new GetAccountingAttachmentsQueryHandler(ctx).Handle(new GetAccountingAttachmentsQuery { JournalEntryId = jeId }, CancellationToken.None);
        list.Should().ContainSingle(x => x.FileName == "invoice.pdf");

        var delInfo = await new DeleteAccountingAttachmentCommandHandler(ctx).Handle(new DeleteAccountingAttachmentCommand { Id = att.Id }, CancellationToken.None);
        delInfo.StoredFileName.Should().Be("att-123.pdf");

        (await ctx.AccountingAttachments.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task FinancialReports_ShouldIncludeLegacyDirectPostingsOnSummaryAccounts_AndKeepBalanceSheetBalanced()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();

        // Simulate legacy pre-validation posted JE directly hitting summary accounts (Account 2 = Current Assets, Account 40 = Revenues)
        ctx.JournalEntries.Add(new JournalEntry
        {
            EntryNumber = "JE-LEGACY-SUM",
            EntryDate = new DateTime(2026, 6, 15),
            Description = "حركة تاريخية على حساب تجميعي",
            Status = JournalEntryStatus.Posted,
            CurrencyId = 1,
            ExchangeRate = 1m,
            FiscalPeriodId = 3,
            Lines = new List<JournalEntryLine>
            {
                new() { AccountId = 2, DebitAmount = 1500m, BaseDebitAmount = 1500m, LineOrder = 1 },
                new() { AccountId = 40, CreditAmount = 1500m, BaseCreditAmount = 1500m, LineOrder = 2 }
            }
        });
        await ctx.SaveChangesAsync();

        var tb = await new GetTrialBalanceQueryHandler(ctx).Handle(new GetTrialBalanceQuery
        {
            FromDate = new DateTime(2026, 1, 1),
            ToDate = new DateTime(2026, 12, 31)
        }, CancellationToken.None);
        tb.TotalClosingDebit.Should().Be(1500m);
        tb.TotalClosingCredit.Should().Be(1500m);

        var bs = await new GetBalanceSheetQueryHandler(ctx).Handle(new GetBalanceSheetQuery
        {
            ToDate = new DateTime(2026, 12, 31)
        }, CancellationToken.None);
        bs.TotalAssets.Should().Be(1500m);
        bs.CurrentPeriodNetIncome.Should().Be(1500m);
        bs.IsBalanced.Should().BeTrue();
        bs.Difference.Should().Be(0m);
    }
}
