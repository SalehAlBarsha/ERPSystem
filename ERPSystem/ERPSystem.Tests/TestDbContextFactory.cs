using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Tests;

public static class TestDbContextFactory
{
    public static ERPDbContext CreateDbContext(string? dbName = null)
    {
        dbName ??= Guid.NewGuid().ToString();
        var options = new DbContextOptionsBuilder<ERPDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .EnableSensitiveDataLogging()
            .Options;

        var context = new ERPDbContext(options);
        SeedDefaultData(context);
        return context;
    }

    private static void SeedDefaultData(ERPDbContext context)
    {
        // 1. Currencies
        var baseCurrency = new Currency
        {
            Id = 1,
            Code = "SAR",
            NameAr = "ريال سعودي",
            NameEn = "Saudi Riyal",
            IsBaseCurrency = true,
            ExchangeRate = 1.0m,
            IsActive = true
        };
        context.Currencies.Add(baseCurrency);

        // 2. Fiscal Periods
        var fiscalYear = new FiscalYear
        {
            Id = 1,
            YearName = "2026",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            IsClosed = false
        };
        context.FiscalYears.Add(fiscalYear);

        var fiscalPeriod = new FiscalPeriod
        {
            Id = 1,
            FiscalYearId = 1,
            PeriodNumber = 1,
            PeriodName = "Q1 2026",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 3, 31),
            IsClosed = false
        };
        context.FiscalPeriods.Add(fiscalPeriod);

        // 3. Accounts for Inventory Posting
        var inventoryAccount = new Account { Id = 101, AccountCode = "1201", AccountNameAr = "حساب المخزون الرئيسية", AccountNameEn = "Main Inventory Account", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, IsActive = true };
        var destInventoryAccount = new Account { Id = 102, AccountCode = "1202", AccountNameAr = "حساب المخزون الفرعي", AccountNameEn = "Sub Inventory Account", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, IsActive = true };
        var cogsAccount = new Account { Id = 103, AccountCode = "5101", AccountNameAr = "تكلفة البضاعة المباعة", AccountNameEn = "COGS", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, IsActive = true };
        var adjAccount = new Account { Id = 104, AccountCode = "5102", AccountNameAr = "تسويات المخزون", AccountNameEn = "Inventory Adjustment", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, IsActive = true };
        var transitAccount = new Account { Id = 105, AccountCode = "1205", AccountNameAr = "بضاعة بالطريق", AccountNameEn = "Goods In Transit", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, IsActive = true };
        var openingAccount = new Account { Id = 106, AccountCode = "3101", AccountNameAr = "رصيد أول المدة", AccountNameEn = "Opening Balance Equity", AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, IsActive = true };
        var vendorAccount = new Account { Id = 107, AccountCode = "2101", AccountNameAr = "حساب الموردين", AccountNameEn = "Accounts Payable", AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, IsActive = true };
        var purchaseReturnAccount = new Account { Id = 108, AccountCode = "5103", AccountNameAr = "مردودات المشتريات", AccountNameEn = "Purchase Returns", AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, IsActive = true };
        var salesReturnAccount = new Account { Id = 109, AccountCode = "4103", AccountNameAr = "مردودات المبيعات", AccountNameEn = "Sales Returns", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, IsActive = true };

        context.Accounts.AddRange(inventoryAccount, destInventoryAccount, cogsAccount, adjAccount, transitAccount, openingAccount, vendorAccount, purchaseReturnAccount, salesReturnAccount);

        // 4. Inventory System Settings
        var settings = new List<SystemSetting>
        {
            new SystemSetting { Group = "Inventory", Key = "InventoryAccountId", Value = "101" },
            new SystemSetting { Group = "Inventory", Key = "COGSAccountId", Value = "103" },
            new SystemSetting { Group = "Inventory", Key = "InventoryAdjustmentAccountId", Value = "104" },
            new SystemSetting { Group = "Inventory", Key = "GoodsInTransitAccountId", Value = "105" },
            new SystemSetting { Group = "Inventory", Key = "OpeningBalanceEquityAccountId", Value = "106" },
            new SystemSetting { Group = "Inventory", Key = "PurchaseReturnAccountId", Value = "108" },
            new SystemSetting { Group = "Inventory", Key = "SalesReturnAccountId", Value = "109" },
            new SystemSetting { Group = "Inventory", Key = "InventoryRequireCostCenter", Value = "false" }
        };
        context.SystemSettings.AddRange(settings);

        // 5. Warehouses
        var mainWarehouse = new Warehouse
        {
            Id = 1,
            Code = "WH-01",
            NameAr = "المستودع الرئيسي",
            NameEn = "Main Warehouse",
            IsActive = true,
            InventoryAccountId = 101
        };
        var destWarehouse = new Warehouse
        {
            Id = 2,
            Code = "WH-02",
            NameAr = "مستودع الفعالية",
            NameEn = "Secondary Warehouse",
            IsActive = true,
            InventoryAccountId = 102
        };
        context.Warehouses.AddRange(mainWarehouse, destWarehouse);

        context.SaveChanges();
    }
}
