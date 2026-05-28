using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.System.Entities;
using BCrypt.Net;

namespace ERPSystem.Infrastructure.Data;

public static class DbInitializer
{
    public static void Initialize(ERPDbContext context)
    {
        // Seed accounts if none exist
        if (!context.Accounts.Any())
        {
            var accounts = new Account[]
            {
                new Account { AccountCode = "1", AccountNameAr = "ط§ظ„ط£طµظˆظ„", AccountNameEn = "Assets", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "2", AccountNameAr = "ط§ظ„ط®طµظˆظ…", AccountNameEn = "Liabilities", AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "3", AccountNameAr = "ط­ظ‚ظˆظ‚ ط§ظ„ظ…ظ„ظƒظٹط©", AccountNameEn = "Equity", AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "4", AccountNameAr = "ط§ظ„ط¥ظٹط±ط§ط¯ط§طھ", AccountNameEn = "Revenues", AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "5", AccountNameAr = "ط§ظ„ظ…طµط±ظˆظپط§طھ", AccountNameEn = "Expenses", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow }
            };
            context.Accounts.AddRange(accounts);
            context.SaveChanges();
        }

        // Seed currencies if none exist
        if (!context.Currencies.Any())
        {
            var currencies = new Currency[]
            {
                new Currency { Code = "LYD", NameAr = "ط¯ظٹظ†ط§ط± ظ„ظٹط¨ظٹ", NameEn = "Libyan Dinar", ExchangeRate = 1m, IsBaseCurrency = true, CreatedAt = DateTime.UtcNow },
                new Currency { Code = "USD", NameAr = "ط¯ظˆظ„ط§ط± ط£ظ…ط±ظٹظƒظٹ", NameEn = "US Dollar", ExchangeRate = 4.8m, IsBaseCurrency = false, CreatedAt = DateTime.UtcNow }
            };
            context.Currencies.AddRange(currencies);
            context.SaveChanges();
        }

        // Seed fiscal year if none exist
        if (!context.FiscalYears.Any())
        {
            var fiscalYear = new FiscalYear
            {
                YearName = "2026",
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                IsClosed = false,
                CreatedAt = DateTime.UtcNow
            };
            context.FiscalYears.Add(fiscalYear);
            context.SaveChanges();

            var monthNames = new[] { "ظٹظ†ط§ظٹط±", "ظپط¨ط±ط§ظٹط±", "ظ…ط§ط±ط³", "ط£ط¨ط±ظٹظ„", "ظ…ط§ظٹظˆ", "ظٹظˆظ†ظٹظˆ", "ظٹظˆظ„ظٹظˆ", "ط£ط؛ط³ط·ط³", "ط³ط¨طھظ…ط¨ط±", "ط£ظƒطھظˆط¨ط±", "ظ†ظˆظپظ…ط¨ط±", "ط¯ظٹط³ظ…ط¨ط±" };
            for (int m = 1; m <= 12; m++)
            {
                context.FiscalPeriods.Add(new FiscalPeriod
                {
                    FiscalYearId = fiscalYear.Id,
                    PeriodName = monthNames[m - 1] + " 2026",
                    PeriodNumber = m,
                    StartDate = new DateTime(2026, m, 1),
                    EndDate = new DateTime(2026, m, DateTime.DaysInMonth(2026, m)),
                    IsClosed = false,
                    CreatedAt = DateTime.UtcNow
                });
            }
            context.SaveChanges();
        }

        // Seed System Settings
        if (!context.SystemSettings.Any())
        {
            var settings = new SystemSetting[]
            {
                new SystemSetting { Key = "CompanyNameAr", Value = "ط´ط±ظƒط© ط§ظ„ظ†ط¸ط§ظ… ط§ظ„ط­ط¯ظٹط«", Group = "General" },
                new SystemSetting { Key = "CompanyNameEn", Value = "Modern System Co.", Group = "General" },
                new SystemSetting { Key = "LogoUrl", Value = "", Group = "General" },
                new SystemSetting { Key = "TaxNumber", Value = "300000000000003", Group = "General" },
                new SystemSetting { Key = "CRNumber", Value = "1010000000", Group = "General" },
                new SystemSetting { Key = "DefaultCurrency", Value = "LYD", Group = "Accounting" },
                new SystemSetting { Key = "EnableAuditLog", Value = "true", Group = "Security" },
                new SystemSetting { Key = "RequirePasswordComplexity", Value = "false", Group = "Security" },
                new SystemSetting { Key = "ReportHeader", Value = "ط±ط£ط³ ط§ظ„طھظ‚ط±ظٹط± ط§ظ„ط§ظپطھط±ط§ط¶ظٹ", Group = "Printing" },
                new SystemSetting { Key = "ReportFooter", Value = "طھط°ظٹظٹظ„ ط§ظ„طھظ‚ط±ظٹط± ط§ظ„ط§ظپطھط±ط§ط¶ظٹ", Group = "Printing" },
                new SystemSetting { Key = "CurrencyFractionDigits", Value = "3", Group = "Accounting" },
                
                // HR Regulations & Account Bindings
                new SystemSetting { Key = "PayrollExpenseAccountId", Value = "", Group = "HR" },
                new SystemSetting { Key = "PayrollPayableAccountId", Value = "", Group = "HR" },
                new SystemSetting { Key = "HRAbsenceDeductionRate", Value = "1.0", Group = "HR" },
                new SystemSetting { Key = "HRGracePeriodMinutes", Value = "15", Group = "HR" }
            };
            context.SystemSettings.AddRange(settings);
            context.SaveChanges();
        }

        // Seed Inventory System Settings
        var inventorySettingKeys = new[] { "InventoryCostingMethod", "DefaultInventoryAccountId", "DefaultCOGSAccountId",
            "InventoryLossAccountId", "InventoryGainAccountId", "OpeningBalanceAccountId", "GoodsInTransitAccountId" };
        var existingInvSettings = context.SystemSettings.Where(s => inventorySettingKeys.Contains(s.Key)).Select(s => s.Key).ToHashSet();
        var invSettings = new[]
        {
            new SystemSetting { Key = "InventoryCostingMethod", Value = "WeightedAverage", Group = "Inventory", Description = "ط·ط±ظٹظ‚ط© طھظ‚ظٹظٹظ… ط§ظ„ظ…ط®ط²ظˆظ†" },
            new SystemSetting { Key = "DefaultInventoryAccountId", Value = "", Group = "Inventory", Description = "ط­ط³ط§ط¨ ط§ظ„ظ…ط®ط²ظˆظ† ط§ظ„ط§ظپطھط±ط§ط¶ظٹ" },
            new SystemSetting { Key = "DefaultCOGSAccountId", Value = "", Group = "Inventory", Description = "ط­ط³ط§ط¨ طھظƒظ„ظپط© ط§ظ„ط¨ط¶ط§ط¹ط© ط§ظ„ظ…ط¨ط§ط¹ط©" },
            new SystemSetting { Key = "InventoryLossAccountId", Value = "", Group = "Inventory", Description = "ط­ط³ط§ط¨ ط®ط³ط§ط¦ط± ط§ظ„ظ…ط®ط²ظˆظ†" },
            new SystemSetting { Key = "InventoryGainAccountId", Value = "", Group = "Inventory", Description = "ط­ط³ط§ط¨ ظ…ظƒط§ط³ط¨ ط§ظ„ظ…ط®ط²ظˆظ†" },
            new SystemSetting { Key = "OpeningBalanceAccountId", Value = "", Group = "Inventory", Description = "ط­ط³ط§ط¨ ط§ظ„ط£ط±طµط¯ط© ط§ظ„ط§ظپطھطھط§ط­ظٹط©" },
            new SystemSetting { Key = "GoodsInTransitAccountId", Value = "", Group = "Inventory", Description = "ط­ط³ط§ط¨ ط¨ط¶ط§ط¹ط© ظپظٹ ط§ظ„ط·ط±ظٹظ‚" },
        };
        foreach (var s in invSettings)
        {
            if (!existingInvSettings.Contains(s.Key))
                context.SystemSettings.Add(s);
        }
        context.SaveChanges();

        // Seed Default Units of Measure
        if (!context.UnitsOfMeasure.Any())
        {
            context.UnitsOfMeasure.AddRange(new[]
            {
                new UnitOfMeasure { Code = "PCS", NameAr = "ط­ط¨ط©", NameEn = "Piece", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "KG",  NameAr = "ظƒظٹظ„ظˆط¬ط±ط§ظ…", NameEn = "Kilogram", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "BOX", NameAr = "طµظ†ط¯ظˆظ‚", NameEn = "Box", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "M",   NameAr = "ظ…طھط±", NameEn = "Meter", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "L",   NameAr = "ظ„طھط±", NameEn = "Liter", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "TON", NameAr = "ط·ظ†", NameEn = "Ton", CreatedAt = DateTime.UtcNow },
            });
            context.SaveChanges();
        }

        // Seed Permissions
        var permissions = new Permission[]
        {
            new Permission { Code = "JournalEntries.View", NameAr = "ط¹ط±ط¶ ط§ظ„ظ‚ظٹظˆط¯", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Create", NameAr = "ط¥ظ†ط´ط§ط، ظ‚ظٹط¯", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Edit", NameAr = "طھط¹ط¯ظٹظ„ ظ‚ظٹط¯", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Delete", NameAr = "ط­ط°ظپ ظ‚ظٹط¯", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Post", NameAr = "طھط±ط­ظٹظ„ ظ‚ظٹط¯", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Unpost", NameAr = "ط§ط³طھط±ط¬ط§ط¹ ظ‚ظٹط¯", Module = "Accounting", Group = "JournalEntries" },
            
            new Permission { Code = "ReceiptVouchers.View", NameAr = "ط¹ط±ط¶ ط¥ظٹطµط§ظ„ط§طھ ط§ظ„ظ‚ط¨ط¶", Module = "Accounting", Group = "ReceiptVouchers" },
            new Permission { Code = "ReceiptVouchers.Create", NameAr = "ط¥ظ†ط´ط§ط، ط¥ظٹطµط§ظ„ ظ‚ط¨ط¶", Module = "Accounting", Group = "ReceiptVouchers" },
            new Permission { Code = "ReceiptVouchers.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط¥ظٹطµط§ظ„ ظ‚ط¨ط¶", Module = "Accounting", Group = "ReceiptVouchers" },
            new Permission { Code = "ReceiptVouchers.Delete", NameAr = "ط­ط°ظپ ط¥ظٹطµط§ظ„ ظ‚ط¨ط¶", Module = "Accounting", Group = "ReceiptVouchers" },

            new Permission { Code = "PaymentVouchers.View", NameAr = "ط¹ط±ط¶ ط¥ظٹطµط§ظ„ط§طھ ط§ظ„طµط±ظپ", Module = "Accounting", Group = "PaymentVouchers" },
            new Permission { Code = "PaymentVouchers.Create", NameAr = "ط¥ظ†ط´ط§ط، ط¥ظٹطµط§ظ„ طµط±ظپ", Module = "Accounting", Group = "PaymentVouchers" },
            new Permission { Code = "PaymentVouchers.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط¥ظٹطµط§ظ„ طµط±ظپ", Module = "Accounting", Group = "PaymentVouchers" },
            new Permission { Code = "PaymentVouchers.Delete", NameAr = "ط­ط°ظپ ط¥ظٹطµط§ظ„ طµط±ظپ", Module = "Accounting", Group = "PaymentVouchers" },

            new Permission { Code = "Reports.AccountStatement", NameAr = "ظƒط´ظپ ط­ط³ط§ط¨", Module = "Accounting", Group = "Reports" },
            new Permission { Code = "Reports.TrialBalance", NameAr = "ظ…ظٹط²ط§ظ† ط§ظ„ظ…ط±ط§ط¬ط¹ط©", Module = "Accounting", Group = "Reports" },
            new Permission { Code = "Reports.FinancialStatements", NameAr = "ط§ظ„ظ‚ظˆط§ط¦ظ… ط§ظ„ظ…ط§ظ„ظٹط©", Module = "Accounting", Group = "Reports" },

            new Permission { Code = "Settings.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط¥ط¹ط¯ط§ط¯ط§طھ", Module = "System", Group = "Settings" },
            new Permission { Code = "Settings.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط§ظ„ط¥ط¹ط¯ط§ط¯ط§طھ", Module = "System", Group = "Settings" },
            new Permission { Code = "Settings.Users", NameAr = "ط¥ط¯ط§ط±ط© ط§ظ„ظ…ط³طھط®ط¯ظ…ظٹظ†", Module = "System", Group = "Settings" },
            new Permission { Code = "Settings.Roles", NameAr = "ط¥ط¯ط§ط±ط© ط§ظ„ط£ط¯ظˆط§ط±", Module = "System", Group = "Settings" },

            new Permission { Code = "Accounts.View", NameAr = "ط¹ط±ط¶ ط¯ظ„ظٹظ„ ط§ظ„ط­ط³ط§ط¨ط§طھ", Module = "Accounting", Group = "Accounts" },
            new Permission { Code = "Accounts.Create", NameAr = "ط¥ط¶ط§ظپط© ط­ط³ط§ط¨", Module = "Accounting", Group = "Accounts" },
            new Permission { Code = "Accounts.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط­ط³ط§ط¨", Module = "Accounting", Group = "Accounts" },
            new Permission { Code = "Accounts.Delete", NameAr = "ط­ط°ظپ ط­ط³ط§ط¨", Module = "Accounting", Group = "Accounts" },

            new Permission { Code = "Banks.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط¨ظ†ظˆظƒ", Module = "Accounting", Group = "Banks" },
            new Permission { Code = "Banks.Create", NameAr = "ط¥ط¶ط§ظپط© ط¨ظ†ظƒ", Module = "Accounting", Group = "Banks" },
            new Permission { Code = "Banks.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط¨ظ†ظƒ", Module = "Accounting", Group = "Banks" },
            new Permission { Code = "Banks.Delete", NameAr = "ط­ط°ظپ ط¨ظ†ظƒ", Module = "Accounting", Group = "Banks" },

            new Permission { Code = "Safes.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط®ط²ط§ط¦ظ†", Module = "Accounting", Group = "Safes" },
            new Permission { Code = "Safes.Create", NameAr = "ط¥ط¶ط§ظپط© ط®ط²ظٹظ†ط©", Module = "Accounting", Group = "Safes" },
            new Permission { Code = "Safes.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط®ط²ظٹظ†ط©", Module = "Accounting", Group = "Safes" },
            new Permission { Code = "Safes.Delete", NameAr = "ط­ط°ظپ ط®ط²ظٹظ†ط©", Module = "Accounting", Group = "Safes" },

            new Permission { Code = "Customers.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط¹ظ…ظ„ط§ط،", Module = "Accounting", Group = "Customers" },
            new Permission { Code = "Customers.Create", NameAr = "ط¥ط¶ط§ظپط© ط¹ظ…ظٹظ„", Module = "Accounting", Group = "Customers" },
            new Permission { Code = "Customers.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط¹ظ…ظٹظ„", Module = "Accounting", Group = "Customers" },
            new Permission { Code = "Customers.Delete", NameAr = "ط­ط°ظپ ط¹ظ…ظٹظ„", Module = "Accounting", Group = "Customers" },

            new Permission { Code = "Vendors.View", NameAr = "ط¹ط±ط¶ ط§ظ„ظ…ظˆط±ط¯ظٹظ†", Module = "Accounting", Group = "Vendors" },
            new Permission { Code = "Vendors.Create", NameAr = "ط¥ط¶ط§ظپط© ظ…ظˆط±ط¯", Module = "Accounting", Group = "Vendors" },
            new Permission { Code = "Vendors.Edit", NameAr = "طھط¹ط¯ظٹظ„ ظ…ظˆط±ط¯", Module = "Accounting", Group = "Vendors" },
            new Permission { Code = "Vendors.Delete", NameAr = "ط­ط°ظپ ظ…ظˆط±ط¯", Module = "Accounting", Group = "Vendors" },

            new Permission { Code = "CostCenters.View", NameAr = "ط¹ط±ط¶ ظ…ط±ط§ظƒط² ط§ظ„طھظƒظ„ظپط©", Module = "Accounting", Group = "CostCenters" },
            new Permission { Code = "CostCenters.Create", NameAr = "ط¥ط¶ط§ظپط© ظ…ط±ظƒط² طھظƒظ„ظپط©", Module = "Accounting", Group = "CostCenters" },
            new Permission { Code = "CostCenters.Edit", NameAr = "طھط¹ط¯ظٹظ„ ظ…ط±ظƒط² طھظƒظ„ظپط©", Module = "Accounting", Group = "CostCenters" },
            new Permission { Code = "CostCenters.Delete", NameAr = "ط­ط°ظپ ظ…ط±ظƒط² طھظƒظ„ظپط©", Module = "Accounting", Group = "CostCenters" },

            new Permission { Code = "Currencies.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط¹ظ…ظ„ط§طھ", Module = "Accounting", Group = "Currencies" },
            new Permission { Code = "Currencies.Create", NameAr = "ط¥ط¶ط§ظپط© ط¹ظ…ظ„ط©", Module = "Accounting", Group = "Currencies" },
            new Permission { Code = "Currencies.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط¹ظ…ظ„ط©", Module = "Accounting", Group = "Currencies" },
            new Permission { Code = "Currencies.Delete", NameAr = "ط­ط°ظپ ط¹ظ…ظ„ط©", Module = "Accounting", Group = "Currencies" },
            
            // HR Modules (Employees, Contracts, Leaves, Attendance, Payroll)
            new Permission { Code = "Employees.View", NameAr = "ط¹ط±ط¶ ط§ظ„ظ…ظˆط¸ظپظٹظ†", Module = "HR", Group = "Employees" },
            new Permission { Code = "Employees.Create", NameAr = "ط¥ط¶ط§ظپط© ظ…ظˆط¸ظپ", Module = "HR", Group = "Employees" },
            new Permission { Code = "Employees.Edit", NameAr = "طھط¹ط¯ظٹظ„ ظ…ظˆط¸ظپ", Module = "HR", Group = "Employees" },
            new Permission { Code = "Employees.Delete", NameAr = "ط­ط°ظپ ظ…ظˆط¸ظپ", Module = "HR", Group = "Employees" },
            
            new Permission { Code = "Contracts.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط¹ظ‚ظˆط¯", Module = "HR", Group = "Contracts" },
            new Permission { Code = "Contracts.Create", NameAr = "ط¥ظ†ط´ط§ط، ط¹ظ‚ط¯", Module = "HR", Group = "Contracts" },
            new Permission { Code = "Contracts.Edit", NameAr = "طھط¹ط¯ظٹظ„ ط¹ظ‚ط¯", Module = "HR", Group = "Contracts" },
            
            new Permission { Code = "Leaves.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط¥ط¬ط§ط²ط§طھ", Module = "HR", Group = "Leaves" },
            new Permission { Code = "Leaves.Create", NameAr = "ط·ظ„ط¨ ط¥ط¬ط§ط²ط©", Module = "HR", Group = "Leaves" },
            new Permission { Code = "Leaves.Approve", NameAr = "ط§ط¹طھظ…ط§ط¯ ط§ظ„ط¥ط¬ط§ط²ط§طھ", Module = "HR", Group = "Leaves" },
            
            new Permission { Code = "Attendance.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط­ط¶ظˆط±", Module = "HR", Group = "Attendance" },
            new Permission { Code = "Attendance.Edit", NameAr = "طھط³ط¬ظٹظ„ ط§ظ„ط­ط¶ظˆط± ظˆط§ظ„ط؛ظٹط§ط¨", Module = "HR", Group = "Attendance" },
            
            new Permission { Code = "Payroll.View", NameAr = "ط¹ط±ط¶ ظ…ط³ظٹط±ط§طھ ط§ظ„ط±ظˆط§طھط¨", Module = "HR", Group = "Payroll" },
            new Permission { Code = "Payroll.Create", NameAr = "ط¥ظ†ط´ط§ط، ظ…ط³ظٹط± ط±ظˆط§طھط¨", Module = "HR", Group = "Payroll" },
            new Permission { Code = "Payroll.Post", NameAr = "ط§ط¹طھظ…ط§ط¯ ظˆطھط±ط­ظٹظ„ ط§ظ„ط±ظˆط§طھط¨", Module = "HR", Group = "Payroll" },

            // Dashboard
            new Permission { Code = "Dashboard.View", NameAr = "ط¹ط±ط¶ ظ„ظˆط­ط© ط§ظ„طھط­ظƒظ…", Module = "System", Group = "Dashboard" },

            // Inventory Module - Master Data
            new Permission { Code = "ItemCategories.View", NameAr = "ط¹ط±ط¶ طھطµظ†ظٹظپط§طھ ط§ظ„ط£طµظ†ط§ظپ", Module = "Inventory", Group = "ItemCategories" },
            new Permission { Code = "ItemCategories.Create", NameAr = "ط¥ط¶ط§ظپط© طھطµظ†ظٹظپ", Module = "Inventory", Group = "ItemCategories" },
            new Permission { Code = "ItemCategories.Edit", NameAr = "طھط¹ط¯ظٹظ„ طھطµظ†ظٹظپ", Module = "Inventory", Group = "ItemCategories" },
            new Permission { Code = "ItemCategories.Delete", NameAr = "ط­ط°ظپ طھطµظ†ظٹظپ", Module = "Inventory", Group = "ItemCategories" },

            new Permission { Code = "UnitsOfMeasure.View", NameAr = "ط¹ط±ط¶ ظˆط­ط¯ط§طھ ط§ظ„ظ‚ظٹط§ط³", Module = "Inventory", Group = "UnitsOfMeasure" },
            new Permission { Code = "UnitsOfMeasure.Create", NameAr = "ط¥ط¶ط§ظپط© ظˆط­ط¯ط© ظ‚ظٹط§ط³", Module = "Inventory", Group = "UnitsOfMeasure" },
            new Permission { Code = "UnitsOfMeasure.Edit", NameAr = "طھط¹ط¯ظٹظ„ ظˆط­ط¯ط© ظ‚ظٹط§ط³", Module = "Inventory", Group = "UnitsOfMeasure" },
            new Permission { Code = "UnitsOfMeasure.Delete", NameAr = "ط­ط°ظپ ظˆط­ط¯ط© ظ‚ظٹط§ط³", Module = "Inventory", Group = "UnitsOfMeasure" },

            new Permission { Code = "Warehouses.View", NameAr = "ط¹ط±ط¶ ط§ظ„ظ…ط³طھظˆط¯ط¹ط§طھ", Module = "Inventory", Group = "Warehouses" },
            new Permission { Code = "Warehouses.Create", NameAr = "ط¥ط¶ط§ظپط© ظ…ط³طھظˆط¯ط¹", Module = "Inventory", Group = "Warehouses" },
            new Permission { Code = "Warehouses.Edit", NameAr = "طھط¹ط¯ظٹظ„ ظ…ط³طھظˆط¯ط¹", Module = "Inventory", Group = "Warehouses" },
            new Permission { Code = "Warehouses.Delete", NameAr = "ط­ط°ظپ ظ…ط³طھظˆط¯ط¹", Module = "Inventory", Group = "Warehouses" },

            new Permission { Code = "Items.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط£طµظ†ط§ظپ", Module = "Inventory", Group = "Items" },
            new Permission { Code = "Items.Create", NameAr = "ط¥ط¶ط§ظپط© طµظ†ظپ", Module = "Inventory", Group = "Items" },
            new Permission { Code = "Items.Edit", NameAr = "طھط¹ط¯ظٹظ„ طµظ†ظپ", Module = "Inventory", Group = "Items" },
            new Permission { Code = "Items.Delete", NameAr = "ط­ط°ظپ طµظ†ظپ", Module = "Inventory", Group = "Items" },

            // Inventory Module - Movements
            new Permission { Code = "GoodsReceipt.View", NameAr = "ط¹ط±ط¶ ط£ط°ظˆظ†ط§طھ ط§ظ„ط§ط³طھظ„ط§ظ…", Module = "Inventory", Group = "GoodsReceipt" },
            new Permission { Code = "GoodsReceipt.Create", NameAr = "ط¥ظ†ط´ط§ط، ط¥ط°ظ† ط§ط³طھظ„ط§ظ…", Module = "Inventory", Group = "GoodsReceipt" },
            new Permission { Code = "GoodsReceipt.Approve", NameAr = "ط§ط¹طھظ…ط§ط¯ ط¥ط°ظ† ط§ط³طھظ„ط§ظ…", Module = "Inventory", Group = "GoodsReceipt" },

            new Permission { Code = "GoodsIssue.View", NameAr = "ط¹ط±ط¶ ط£ط°ظˆظ†ط§طھ ط§ظ„طµط±ظپ", Module = "Inventory", Group = "GoodsIssue" },
            new Permission { Code = "GoodsIssue.Create", NameAr = "ط¥ظ†ط´ط§ط، ط¥ط°ظ† طµط±ظپ", Module = "Inventory", Group = "GoodsIssue" },
            new Permission { Code = "GoodsIssue.Approve", NameAr = "ط§ط¹طھظ…ط§ط¯ ط¥ط°ظ† طµط±ظپ", Module = "Inventory", Group = "GoodsIssue" },

            new Permission { Code = "StockTransfer.View", NameAr = "ط¹ط±ط¶ ط§ظ„طھط­ظˆظٹظ„ط§طھ", Module = "Inventory", Group = "StockTransfer" },
            new Permission { Code = "StockTransfer.Create", NameAr = "ط¥ظ†ط´ط§ط، طھط­ظˆظٹظ„", Module = "Inventory", Group = "StockTransfer" },
            new Permission { Code = "StockTransfer.Accept", NameAr = "ظ‚ط¨ظˆظ„ طھط­ظˆظٹظ„ ظˆط§ط±ط¯", Module = "Inventory", Group = "StockTransfer" },
            new Permission { Code = "StockTransfer.Reject", NameAr = "ط±ظپط¶ طھط­ظˆظٹظ„ ظˆط§ط±ط¯", Module = "Inventory", Group = "StockTransfer" },

            new Permission { Code = "InventoryAdjustment.View", NameAr = "ط¹ط±ط¶ ط§ظ„طھط³ظˆظٹط§طھ ط§ظ„ط¬ط±ط¯ظٹط©", Module = "Inventory", Group = "InventoryAdjustment" },
            new Permission { Code = "InventoryAdjustment.Create", NameAr = "ط¥ظ†ط´ط§ط، طھط³ظˆظٹط© ط¬ط±ط¯ظٹط©", Module = "Inventory", Group = "InventoryAdjustment" },
            new Permission { Code = "InventoryAdjustment.Approve", NameAr = "ط§ط¹طھظ…ط§ط¯ طھط³ظˆظٹط© ط¬ط±ط¯ظٹط©", Module = "Inventory", Group = "InventoryAdjustment" },

            new Permission { Code = "PurchaseReturn.View", NameAr = "ط¹ط±ط¶ ظ…ط±طھط¯ ط§ظ„ظ…ط´طھط±ظٹط§طھ", Module = "Inventory", Group = "PurchaseReturn" },
            new Permission { Code = "PurchaseReturn.Create", NameAr = "ط¥ظ†ط´ط§ط، ظ…ط±طھط¯ ظ…ط´طھط±ظٹط§طھ", Module = "Inventory", Group = "PurchaseReturn" },
            new Permission { Code = "PurchaseReturn.Approve", NameAr = "ط§ط¹طھظ…ط§ط¯ ظ…ط±طھط¯ ظ…ط´طھط±ظٹط§طھ", Module = "Inventory", Group = "PurchaseReturn" },

            new Permission { Code = "SalesReturn.View", NameAr = "ط¹ط±ط¶ ظ…ط±طھط¯ ط§ظ„ظ…ط¨ظٹط¹ط§طھ", Module = "Inventory", Group = "SalesReturn" },
            new Permission { Code = "SalesReturn.Create", NameAr = "ط¥ظ†ط´ط§ط، ظ…ط±طھط¯ ظ…ط¨ظٹط¹ط§طھ", Module = "Inventory", Group = "SalesReturn" },
            new Permission { Code = "SalesReturn.Approve", NameAr = "ط§ط¹طھظ…ط§ط¯ ظ…ط±طھط¯ ظ…ط¨ظٹط¹ط§طھ", Module = "Inventory", Group = "SalesReturn" },

            new Permission { Code = "OpeningBalance.View", NameAr = "ط¹ط±ط¶ ط§ظ„ط£ط±طµط¯ط© ط§ظ„ط§ظپطھطھط§ط­ظٹط©", Module = "Inventory", Group = "OpeningBalance" },
            new Permission { Code = "OpeningBalance.Create", NameAr = "ط¥ظ†ط´ط§ط، ط±طµظٹط¯ ط§ظپطھطھط§ط­ظٹ", Module = "Inventory", Group = "OpeningBalance" },
            new Permission { Code = "ItemBatches.View", NameAr = "عرض الدفعات وتواريخ الصلاحية", Module = "Inventory", Group = "Batches" },
            new Permission { Code = "ItemSerials.View", NameAr = "عرض وتتبع الأرقام التسلسلية", Module = "Inventory", Group = "Serials" },

                        // Procurement Module
            new Permission { Code = "PurchaseRequests.View", NameAr = "عرض طلبات الشراء", Module = "Procurement", Group = "PurchaseRequests" },
            new Permission { Code = "PurchaseRequests.Create", NameAr = "إضافة طلب شراء", Module = "Procurement", Group = "PurchaseRequests" },
            new Permission { Code = "PurchaseRequests.Edit", NameAr = "تعديل طلب شراء", Module = "Procurement", Group = "PurchaseRequests" },
            new Permission { Code = "PurchaseRequests.Delete", NameAr = "حذف طلب شراء", Module = "Procurement", Group = "PurchaseRequests" },

            new Permission { Code = "SupplierQuotations.View", NameAr = "عرض عروض الموردين", Module = "Procurement", Group = "SupplierQuotations" },
            new Permission { Code = "SupplierQuotations.Create", NameAr = "إضافة عرض مورد", Module = "Procurement", Group = "SupplierQuotations" },
            new Permission { Code = "SupplierQuotations.Edit", NameAr = "تعديل عرض مورد", Module = "Procurement", Group = "SupplierQuotations" },
            new Permission { Code = "SupplierQuotations.Delete", NameAr = "حذف عرض مورد", Module = "Procurement", Group = "SupplierQuotations" },
            new Permission { Code = "SupplierQuotations.Compare", NameAr = "مقارنة عروض الموردين", Module = "Procurement", Group = "SupplierQuotations" },

            new Permission { Code = "PurchaseOrders.View", NameAr = "عرض أوامر الشراء", Module = "Procurement", Group = "PurchaseOrders" },
            new Permission { Code = "PurchaseOrders.Create", NameAr = "إضافة أمر شراء", Module = "Procurement", Group = "PurchaseOrders" },
            new Permission { Code = "PurchaseOrders.Edit", NameAr = "تعديل أمر شراء", Module = "Procurement", Group = "PurchaseOrders" },
            new Permission { Code = "PurchaseOrders.Delete", NameAr = "حذف أمر شراء", Module = "Procurement", Group = "PurchaseOrders" },

            new Permission { Code = "GoodsReceipts.View", NameAr = "عرض محاضر الاستلام", Module = "Procurement", Group = "GoodsReceipts" },
            new Permission { Code = "GoodsReceipts.Create", NameAr = "إضافة محضر استلام", Module = "Procurement", Group = "GoodsReceipts" },
            new Permission { Code = "GoodsReceipts.Edit", NameAr = "تعديل محضر استلام", Module = "Procurement", Group = "GoodsReceipts" },

            new Permission { Code = "ReceiptInspections.View", NameAr = "عرض تقارير الفحص", Module = "Procurement", Group = "ReceiptInspections" },
            new Permission { Code = "ReceiptInspections.Create", NameAr = "إضافة تقرير فحص", Module = "Procurement", Group = "ReceiptInspections" },

            new Permission { Code = "ProcurementSettings.View", NameAr = "عرض إعدادات المشتريات", Module = "Procurement", Group = "Settings" },
            new Permission { Code = "ProcurementSettings.Edit", NameAr = "تعديل إعدادات المشتريات", Module = "Procurement", Group = "Settings" },

            new Permission { Code = "SupplierFollowUps.View", NameAr = "عرض متابعات الموردين", Module = "Procurement", Group = "FollowUps" },
            new Permission { Code = "SupplierFollowUps.Create", NameAr = "إضافة متابعة مورد", Module = "Procurement", Group = "FollowUps" },

            // Inventory Module - Reports
            new Permission { Code = "InventoryReports.View", NameAr = "ط¹ط±ط¶ طھظ‚ط§ط±ظٹط± ط§ظ„ظ…ط®ط²ظˆظ†", Module = "Inventory", Group = "InventoryReports" },
        };

        var existingPermissions = context.Permissions.Select(p => p.Code).ToHashSet();
        var addedPermissions = new List<Permission>();
        foreach (var perm in permissions)
        {
            if (!existingPermissions.Contains(perm.Code))
            {
                context.Permissions.Add(perm);
                addedPermissions.Add(perm);
            }
        }
        if (addedPermissions.Any())
        {
            context.SaveChanges();
            
            // Auto-assign new permissions to System Admin role
            var adminRole = context.AppRoles.FirstOrDefault(r => r.IsSystem);
            if (adminRole != null)
            {
                foreach (var perm in addedPermissions)
                {
                    if (!context.RolePermissions.Any(rp => rp.RoleId == adminRole.Id && rp.PermissionId == perm.Id))
                    {
                        context.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = perm.Id });
                    }
                }
                context.SaveChanges();
            }
        }

        // Seed Roles and Admin User
        if (!context.AppRoles.Any())
        {
            var adminRole = new AppRole
            {
                NameAr = "ظ…ط¯ظٹط± ط§ظ„ظ†ط¸ط§ظ…",
                NameEn = "System Admin",
                Description = "ظ„ظ‡ ظƒط§ظپط© ط§ظ„طµظ„ط§ط­ظٹط§طھ ط¹ظ„ظ‰ ط§ظ„ظ†ط¸ط§ظ…",
                IsSystem = true,
                CreatedAt = DateTime.UtcNow
            };
            context.AppRoles.Add(adminRole);
            context.SaveChanges();

            // Assign all permissions to Admin
            var allPermissions = context.Permissions.ToList();
            foreach (var p in allPermissions)
            {
                context.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = p.Id });
            }
            context.SaveChanges();

            var adminUser = new AppUser
            {
                Username = "admin",
                FullNameAr = "ظ…ط¯ظٹط± ط§ظ„ظ†ط¸ط§ظ…",
                FullNameEn = "Administrator",
                Email = "admin@erp.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            adminUser.Roles.Add(adminRole);
            context.AppUsers.Add(adminUser);
            context.SaveChanges();
        }
    }
}

