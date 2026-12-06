using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ERPSystem.Tests.Accounting;

public static class AccountingTestDbHelper
{
    public static ERPDbContext CreateContext(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<ERPDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        var ctx = new ERPDbContext(options);
        ctx.Database.EnsureCreated();
        Seed(ctx);
        return ctx;
    }

    private static void Seed(ERPDbContext ctx)
    {
        var lyd = new Currency { Id = 1, Code = "LYD", NameAr = "دينار ليبي", NameEn = "Libyan Dinar", ExchangeRate = 1m, IsBaseCurrency = true, IsActive = true };
        var usd = new Currency { Id = 2, Code = "USD", NameAr = "دولار أمريكي", NameEn = "US Dollar", ExchangeRate = 4.85m, IsBaseCurrency = false, IsActive = true };
        ctx.Currencies.AddRange(lyd, usd);

        var fy2025 = new FiscalYear { Id = 1, YearName = "2025", StartDate = new DateTime(2025, 1, 1), EndDate = new DateTime(2025, 12, 31), IsClosed = false };
        var fy2026 = new FiscalYear { Id = 2, YearName = "2026", StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 12, 31), IsClosed = false };
        ctx.FiscalYears.AddRange(fy2025, fy2026);

        var p2025 = new FiscalPeriod { Id = 1, FiscalYearId = 1, PeriodNumber = 1, PeriodName = "2025 Full", StartDate = new DateTime(2025, 1, 1), EndDate = new DateTime(2025, 12, 31), IsClosed = false };
        var p2026Q1 = new FiscalPeriod { Id = 2, FiscalYearId = 2, PeriodNumber = 1, PeriodName = "Q1 2026", StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 3, 31), IsClosed = false };
        var p2026Q2 = new FiscalPeriod { Id = 3, FiscalYearId = 2, PeriodNumber = 2, PeriodName = "Q2 2026", StartDate = new DateTime(2026, 4, 1), EndDate = new DateTime(2026, 6, 30), IsClosed = false };
        var p2026Q3 = new FiscalPeriod { Id = 4, FiscalYearId = 2, PeriodNumber = 3, PeriodName = "Q3 2026", StartDate = new DateTime(2026, 7, 1), EndDate = new DateTime(2026, 9, 30), IsClosed = false };
        var p2026Q4 = new FiscalPeriod { Id = 5, FiscalYearId = 2, PeriodNumber = 4, PeriodName = "Q4 2026", StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2026, 12, 31), IsClosed = false };
        ctx.FiscalPeriods.AddRange(p2025, p2026Q1, p2026Q2, p2026Q3, p2026Q4);

        var accounts = new List<Account>
        {
            new() { Id = 1, AccountCode = "1", AccountNameAr = "الأصول", AccountNameEn = "Assets", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, IsActive = true },
            new() { Id = 2, AccountCode = "11", AccountNameAr = "الأصول المتداولة", AccountNameEn = "Current Assets", ParentAccountId = 1, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 2, IsSummary = true, IsActive = true },
            new() { Id = 1101, AccountCode = "1101", AccountNameAr = "الخزينة الرئيسية", AccountNameEn = "Main Safe", ParentAccountId = 2, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 3, IsSummary = false, IsActive = true },
            new() { Id = 1102, AccountCode = "1102", AccountNameAr = "البنك الرئيسي", AccountNameEn = "Main Bank", ParentAccountId = 2, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 3, IsSummary = false, IsActive = true },
            new() { Id = 1103, AccountCode = "1103", AccountNameAr = "شيكات تحت التحصيل", AccountNameEn = "Checks Under Collection", ParentAccountId = 2, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 3, IsSummary = false, IsActive = true },
            new() { Id = 1104, AccountCode = "1104", AccountNameAr = "ذمم العملاء", AccountNameEn = "Receivables", ParentAccountId = 2, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 3, IsSummary = false, IsActive = true },
            new() { Id = 1105, AccountCode = "1105", AccountNameAr = "المخزون", AccountNameEn = "Inventory", ParentAccountId = 2, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 3, IsSummary = false, IsActive = true },
            new() { Id = 1201, AccountCode = "1201", AccountNameAr = "المعدات والأصول الثابتة", AccountNameEn = "Fixed Assets", ParentAccountId = 1, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = true },

            new() { Id = 20, AccountCode = "2", AccountNameAr = "الالتزامات", AccountNameEn = "Liabilities", AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, IsActive = true },
            new() { Id = 2101, AccountCode = "2101", AccountNameAr = "ذمم الموردين", AccountNameEn = "Payables", ParentAccountId = 20, AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true },
            new() { Id = 2102, AccountCode = "2102", AccountNameAr = "أوراق الدفع", AccountNameEn = "Notes Payable", ParentAccountId = 20, AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true },

            new() { Id = 30, AccountCode = "3", AccountNameAr = "حقوق الملكية", AccountNameEn = "Equity", AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, IsActive = true },
            new() { Id = 3101, AccountCode = "3101", AccountNameAr = "رأس المال", AccountNameEn = "Capital", ParentAccountId = 30, AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true },
            new() { Id = 3102, AccountCode = "3102", AccountNameAr = "الأرباح المحتجزة", AccountNameEn = "Retained Earnings", ParentAccountId = 30, AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true },

            new() { Id = 40, AccountCode = "4", AccountNameAr = "الإيرادات", AccountNameEn = "Revenues", AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, IsActive = true },
            new() { Id = 4101, AccountCode = "4101", AccountNameAr = "إيرادات المبيعات", AccountNameEn = "Sales Revenue", ParentAccountId = 40, AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true },

            new() { Id = 50, AccountCode = "5", AccountNameAr = "المصروفات", AccountNameEn = "Expenses", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, IsActive = true },
            new() { Id = 5101, AccountCode = "5101", AccountNameAr = "تكلفة المبيعات", AccountNameEn = "COGS", ParentAccountId = 50, AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = true },
            new() { Id = 5201, AccountCode = "5201", AccountNameAr = "مصاريف عمومية وإدارية", AccountNameEn = "Admin Expense", ParentAccountId = 50, AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = true },
            new() { Id = 5202, AccountCode = "5202", AccountNameAr = "حساب غير نشط", AccountNameEn = "Inactive Exp", ParentAccountId = 50, AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = false }
        };
        ctx.Accounts.AddRange(accounts);

        ctx.Safes.Add(new Safe { Id = 1, NameAr = "الخزينة الرئيسية", NameEn = "Main Safe", AccountId = 1101, IsActive = true });
        ctx.Banks.Add(new Bank { Id = 1, NameAr = "مصرف الجمهورية", NameEn = "Al-Gumhouria Bank", AccountNumber = "BK-001", AccountId = 1102, IsActive = true });

        ctx.CostCenters.AddRange(
            new CostCenter { Id = 1, Code = "CC-ROOT", NameAr = "الإدارة العامة", NameEn = "HQ", IsActive = true },
            new CostCenter { Id = 2, Code = "CC-01", NameAr = "فرع طرابلس", NameEn = "Tripoli", ParentId = 1, IsActive = true },
            new CostCenter { Id = 3, Code = "CC-02", NameAr = "فرع بنغازي", NameEn = "Benghazi", ParentId = 1, IsActive = true }
        );

        ctx.CustomerCategories.Add(new CustomerCategory { Id = 1, Code = "CAT-C1", NameAr = "عملاء التجزئة", NameEn = "Retail", IsActive = true });
        ctx.VendorCategories.Add(new VendorCategory { Id = 1, Code = "CAT-V1", NameAr = "موردو الأجهزة", NameEn = "Hardware", IsActive = true });

        ctx.Customers.AddRange(
            new Customer { Id = 1, Code = "C000001", NameAr = "شركة الأمل", NameEn = "Al-Amal", CategoryId = 1, AccountId = 1104, IsActive = true },
            new Customer { Id = 2, Code = "C000002", NameAr = "مؤسسة النور", NameEn = "Al-Noor", CategoryId = 1, AccountId = 1104, IsActive = true }
        );

        ctx.Vendors.AddRange(
            new Vendor { Id = 1, Code = "V000001", NameAr = "مورد الشرق", NameEn = "East Vendor", CategoryId = 1, AccountId = 2101, IsActive = true },
            new Vendor { Id = 2, Code = "V000002", NameAr = "مورد الغرب", NameEn = "West Vendor", CategoryId = 1, AccountId = 2101, IsActive = true }
        );

        ctx.AccountingSettings.Add(new AccountingSettings
        {
            Id = 1,
            AllowEditPostedEntries = false,
            RetainedEarningsAccountId = 3102,
            UseCheckLifecycle = true,
            ChecksUnderCollectionAccountId = 1103,
            NotesPayableAccountId = 2102,
            OpeningBalanceMode = OpeningBalanceMode.AccountField,
            PartyBalanceSource = PartyBalanceSource.StoredLedger
        });

        ctx.SystemSettings.AddRange(
            new SystemSetting { Key = "CustomerReceivableAccountId", Value = "1104", Group = "Accounting" },
            new SystemSetting { Key = "DefaultCustomerAccountId", Value = "1104", Group = "Accounting" },
            new SystemSetting { Key = "VendorPayableAccountId", Value = "2101", Group = "Accounting" },
            new SystemSetting { Key = "DefaultVendorAccountId", Value = "2101", Group = "Accounting" },
            new SystemSetting { Key = "InventoryAccountId", Value = "1105", Group = "Inventory" },
            new SystemSetting { Key = "COGSAccountId", Value = "5101", Group = "Inventory" },
            new SystemSetting { Key = "InventoryAdjustmentAccountId", Value = "5201", Group = "Inventory" },
            new SystemSetting { Key = "GoodsInTransitAccountId", Value = "2101", Group = "Inventory" },
            new SystemSetting { Key = "PurchaseReturnAccountId", Value = "2101", Group = "Inventory" }
        );

        ctx.SaveChanges();
    }
}
