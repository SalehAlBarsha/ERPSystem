using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Domain.POS.Entities;
using BCrypt.Net;

namespace ERPSystem.Infrastructure.Data;

public static class DbInitializer
{
    public static void Initialize(ERPDbContext context)
    {
        // Seed/Update accounts
        var accounts = new Account[]
        {
            new Account { AccountCode = "1", AccountNameAr = "الأصول", AccountNameEn = "Assets", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "2", AccountNameAr = "الخصوم", AccountNameEn = "Liabilities", AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "3", AccountNameAr = "حقوق الملكية", AccountNameEn = "Equity", AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "4", AccountNameAr = "الإيرادات", AccountNameEn = "Revenues", AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "5", AccountNameAr = "المصروفات", AccountNameEn = "Expenses", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow }
        };
        var existingAccounts = context.Accounts.ToDictionary(a => a.AccountCode);
        foreach (var acc in accounts)
        {
            if (!existingAccounts.TryGetValue(acc.AccountCode, out var existing))
            {
                context.Accounts.Add(acc);
            }
            else
            {
                if (existing.AccountNameAr != acc.AccountNameAr)
                {
                    existing.AccountNameAr = acc.AccountNameAr;
                }
            }
        }
        context.SaveChanges();

        // Seed/Update currencies
        var currencies = new Currency[]
        {
            new Currency { Code = "LYD", NameAr = "دينار ليبي", NameEn = "Libyan Dinar", ExchangeRate = 1m, IsBaseCurrency = true, CreatedAt = DateTime.UtcNow },
            new Currency { Code = "USD", NameAr = "دولار أمريكي", NameEn = "US Dollar", ExchangeRate = 4.8m, IsBaseCurrency = false, CreatedAt = DateTime.UtcNow }
        };
        var existingCurrencies = context.Currencies.ToDictionary(c => c.Code);
        foreach (var cur in currencies)
        {
            if (!existingCurrencies.TryGetValue(cur.Code, out var existing))
            {
                context.Currencies.Add(cur);
            }
            else
            {
                if (existing.NameAr != cur.NameAr)
                {
                    existing.NameAr = cur.NameAr;
                }
            }
        }
        context.SaveChanges();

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

            var monthNames = new[] { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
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

        // Seed/Update System Settings
        var settings = new SystemSetting[]
        {
            new SystemSetting { Key = "CompanyNameAr", Value = "شركة النظام الحديث", Group = "General" },
            new SystemSetting { Key = "CompanyNameEn", Value = "Modern System Co.", Group = "General" },
            new SystemSetting { Key = "LogoUrl", Value = "", Group = "General" },
            new SystemSetting { Key = "TaxNumber", Value = "300000000000003", Group = "General" },
            new SystemSetting { Key = "CRNumber", Value = "1010000000", Group = "General" },
            new SystemSetting { Key = "EnableTax", Value = "true", Group = "General" },
            new SystemSetting { Key = "DefaultCurrency", Value = "LYD", Group = "Accounting" },
            new SystemSetting { Key = "EnableAuditLog", Value = "true", Group = "Security" },
            new SystemSetting { Key = "RequirePasswordComplexity", Value = "false", Group = "Security" },
            new SystemSetting { Key = "ReportHeader", Value = "رأس التقرير الافتراضي", Group = "Printing" },
            new SystemSetting { Key = "ReportFooter", Value = "تذييل التقرير الافتراضي", Group = "Printing" },
            new SystemSetting { Key = "CurrencyFractionDigits", Value = "3", Group = "Accounting" },
            new SystemSetting { Key = "PayrollExpenseAccountId", Value = "", Group = "HR" },
            new SystemSetting { Key = "PayrollPayableAccountId", Value = "", Group = "HR" },
            new SystemSetting { Key = "HRAbsenceDeductionRate", Value = "1.0", Group = "HR" },
            new SystemSetting { Key = "HRGracePeriodMinutes", Value = "15", Group = "HR" }
        };
        var existingSettings = context.SystemSettings.ToDictionary(s => s.Key);
        foreach (var s in settings)
        {
            if (!existingSettings.TryGetValue(s.Key, out var existing))
            {
                context.SystemSettings.Add(s);
            }
            else
            {
                if (existing.Value != s.Value && (existing.Value.Contains("ط§") || existing.Value.Contains("ط¹") || string.IsNullOrEmpty(existing.Value)))
                {
                    existing.Value = s.Value;
                }
            }
        }
        context.SaveChanges();

        // Seed/Update Inventory System Settings
        var invSettings = new[]
        {
            new SystemSetting { Key = "InventoryCostingMethod", Value = "WAC", Group = "Inventory", Description = "طريقة تقييم المخزون" },
            new SystemSetting { Key = "InventoryAutoPostJournal", Value = "true", Group = "Inventory", Description = "ترحيل القيود تلقائياً عند الاعتماد" },
            new SystemSetting { Key = "InventoryRequireCostCenter", Value = "true", Group = "Inventory", Description = "إلزامية مركز التكلفة لأذونات الصرف" },
            new SystemSetting { Key = "InventoryAccountId", Value = "", Group = "Inventory", Description = "حساب المخزون الافتراضي" },
            new SystemSetting { Key = "COGSAccountId", Value = "", Group = "Inventory", Description = "حساب تكلفة البضاعة المباعة" },
            new SystemSetting { Key = "InventoryAdjustmentAccountId", Value = "", Group = "Inventory", Description = "حساب تسوية المخزون" },
            new SystemSetting { Key = "GoodsInTransitAccountId", Value = "", Group = "Inventory", Description = "حساب بضاعة في الطريق" },
            new SystemSetting { Key = "PurchaseReturnAccountId", Value = "", Group = "Inventory", Description = "حساب مرتجعات المشتريات" },
            new SystemSetting { Key = "SalesReturnAccountId", Value = "", Group = "Inventory", Description = "حساب مرتجعات المبيعات" },
            new SystemSetting { Key = "OpeningBalanceEquityAccountId", Value = "", Group = "Inventory", Description = "حساب الأرصدة الافتتاحية" },
        };
        foreach (var s in invSettings)
        {
            if (!existingSettings.TryGetValue(s.Key, out var existing))
            {
                context.SystemSettings.Add(s);
            }
            else
            {
                if (existing.Description != s.Description)
                {
                    existing.Description = s.Description;
                }
                if (existing.Value != s.Value && (existing.Value.Contains("ط§") || existing.Value.Contains("ط¹") || string.IsNullOrEmpty(existing.Value)))
                {
                    existing.Value = s.Value;
                }
            }
        }
        context.SaveChanges();

        // Seed Default Units of Measure
        var uoms = new[]
        {
            new UnitOfMeasure { Code = "PCS", NameAr = "حبة", NameEn = "Piece", CreatedAt = DateTime.UtcNow },
            new UnitOfMeasure { Code = "KG",  NameAr = "كيلوجرام", NameEn = "Kilogram", CreatedAt = DateTime.UtcNow },
            new UnitOfMeasure { Code = "BOX", NameAr = "صندوق", NameEn = "Box", CreatedAt = DateTime.UtcNow },
            new UnitOfMeasure { Code = "M",   NameAr = "متر", NameEn = "Meter", CreatedAt = DateTime.UtcNow },
            new UnitOfMeasure { Code = "L",   NameAr = "لتر", NameEn = "Liter", CreatedAt = DateTime.UtcNow },
            new UnitOfMeasure { Code = "TON", NameAr = "طن", NameEn = "Ton", CreatedAt = DateTime.UtcNow },
        };
        var existingUoms = context.UnitsOfMeasure.ToDictionary(u => u.Code);
        foreach (var u in uoms)
        {
            if (!existingUoms.TryGetValue(u.Code, out var existing))
            {
                context.UnitsOfMeasure.Add(u);
            }
            else
            {
                if (existing.NameAr != u.NameAr)
                {
                    existing.NameAr = u.NameAr;
                }
            }
        }
        context.SaveChanges();

        // Seed Permissions
        var permissions = new Permission[]
        {
            new Permission { Code = "JournalEntries.View", NameAr = "عرض القيود", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Create", NameAr = "إنشاء قيد", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Edit", NameAr = "تعديل قيد", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Delete", NameAr = "حذف قيد", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Post", NameAr = "ترحيل قيد", Module = "Accounting", Group = "JournalEntries" },
            new Permission { Code = "JournalEntries.Unpost", NameAr = "استرجاع قيد", Module = "Accounting", Group = "JournalEntries" },
            
            new Permission { Code = "ReceiptVouchers.View", NameAr = "عرض إيصالات القبض", Module = "Accounting", Group = "ReceiptVouchers" },
            new Permission { Code = "ReceiptVouchers.Create", NameAr = "إنشاء إيصال قبض", Module = "Accounting", Group = "ReceiptVouchers" },
            new Permission { Code = "ReceiptVouchers.Edit", NameAr = "تعديل إيصال قبض", Module = "Accounting", Group = "ReceiptVouchers" },
            new Permission { Code = "ReceiptVouchers.Delete", NameAr = "حذف إيصال قبض", Module = "Accounting", Group = "ReceiptVouchers" },

            new Permission { Code = "PaymentVouchers.View", NameAr = "عرض إيصالات الصرف", Module = "Accounting", Group = "PaymentVouchers" },
            new Permission { Code = "PaymentVouchers.Create", NameAr = "إنشاء إيصال صرف", Module = "Accounting", Group = "PaymentVouchers" },
            new Permission { Code = "PaymentVouchers.Edit", NameAr = "تعديل إيصال صرف", Module = "Accounting", Group = "PaymentVouchers" },
            new Permission { Code = "PaymentVouchers.Delete", NameAr = "حذف إيصال صرف", Module = "Accounting", Group = "PaymentVouchers" },

            new Permission { Code = "Reports.AccountStatement", NameAr = "كشف حساب", Module = "Accounting", Group = "Reports" },
            new Permission { Code = "Reports.TrialBalance", NameAr = "ميزان المراجعة", Module = "Accounting", Group = "Reports" },
            new Permission { Code = "Reports.FinancialStatements", NameAr = "القوائم المالية", Module = "Accounting", Group = "Reports" },

            new Permission { Code = "Settings.View", NameAr = "عرض الإعدادات", Module = "System", Group = "Settings" },
            new Permission { Code = "Settings.Edit", NameAr = "تعديل الإعدادات", Module = "System", Group = "Settings" },
            new Permission { Code = "Settings.Users", NameAr = "إدارة المستخدمين", Module = "System", Group = "Settings" },
            new Permission { Code = "Settings.Roles", NameAr = "إدارة الأدوار", Module = "System", Group = "Settings" },

            new Permission { Code = "Accounts.View", NameAr = "عرض دليل الحسابات", Module = "Accounting", Group = "Accounts" },
            new Permission { Code = "Accounts.Create", NameAr = "إضافة حساب", Module = "Accounting", Group = "Accounts" },
            new Permission { Code = "Accounts.Edit", NameAr = "تعديل حساب", Module = "Accounting", Group = "Accounts" },
            new Permission { Code = "Accounts.Delete", NameAr = "حذف حساب", Module = "Accounting", Group = "Accounts" },

            new Permission { Code = "Banks.View", NameAr = "عرض البنوك", Module = "Accounting", Group = "Banks" },
            new Permission { Code = "Banks.Create", NameAr = "إضافة بنك", Module = "Accounting", Group = "Banks" },
            new Permission { Code = "Banks.Edit", NameAr = "تعديل بنك", Module = "Accounting", Group = "Banks" },
            new Permission { Code = "Banks.Delete", NameAr = "حذف بنك", Module = "Accounting", Group = "Banks" },

            new Permission { Code = "Safes.View", NameAr = "عرض الخزائن", Module = "Accounting", Group = "Safes" },
            new Permission { Code = "Safes.Create", NameAr = "إضافة خزينة", Module = "Accounting", Group = "Safes" },
            new Permission { Code = "Safes.Edit", NameAr = "تعديل خزينة", Module = "Accounting", Group = "Safes" },
            new Permission { Code = "Safes.Delete", NameAr = "حذف خزينة", Module = "Accounting", Group = "Safes" },

            new Permission { Code = "Customers.View", NameAr = "عرض العملاء", Module = "Accounting", Group = "Customers" },
            new Permission { Code = "Customers.Create", NameAr = "إضافة عميل", Module = "Accounting", Group = "Customers" },
            new Permission { Code = "Customers.Edit", NameAr = "تعديل عميل", Module = "Accounting", Group = "Customers" },
            new Permission { Code = "Customers.Delete", NameAr = "حذف عميل", Module = "Accounting", Group = "Customers" },

            new Permission { Code = "Vendors.View", NameAr = "عرض الموردين", Module = "Accounting", Group = "Vendors" },
            new Permission { Code = "Vendors.Create", NameAr = "إضافة مورد", Module = "Accounting", Group = "Vendors" },
            new Permission { Code = "Vendors.Edit", NameAr = "تعديل مورد", Module = "Accounting", Group = "Vendors" },
            new Permission { Code = "Vendors.Delete", NameAr = "حذف مورد", Module = "Accounting", Group = "Vendors" },

            new Permission { Code = "CostCenters.View", NameAr = "عرض مراكز التكلفة", Module = "Accounting", Group = "CostCenters" },
            new Permission { Code = "CostCenters.Create", NameAr = "إضافة مركز تكلفة", Module = "Accounting", Group = "CostCenters" },
            new Permission { Code = "CostCenters.Edit", NameAr = "تعديل مركز تكلفة", Module = "Accounting", Group = "CostCenters" },
            new Permission { Code = "CostCenters.Delete", NameAr = "حذف مركز تكلفة", Module = "Accounting", Group = "CostCenters" },

            new Permission { Code = "Currencies.View", NameAr = "عرض العملات", Module = "Accounting", Group = "Currencies" },
            new Permission { Code = "Currencies.Create", NameAr = "إضافة عملة", Module = "Accounting", Group = "Currencies" },
            new Permission { Code = "Currencies.Edit", NameAr = "تعديل عملة", Module = "Accounting", Group = "Currencies" },
            new Permission { Code = "Currencies.Delete", NameAr = "حذف عملة", Module = "Accounting", Group = "Currencies" },
            
            // HR Modules (Employees, Contracts, Leaves, Attendance, Payroll)
            new Permission { Code = "Employees.View", NameAr = "عرض الموظفين", Module = "HR", Group = "Employees" },
            new Permission { Code = "Employees.Create", NameAr = "إضافة موظف", Module = "HR", Group = "Employees" },
            new Permission { Code = "Employees.Edit", NameAr = "تعديل موظف", Module = "HR", Group = "Employees" },
            new Permission { Code = "Employees.Delete", NameAr = "حذف موظف", Module = "HR", Group = "Employees" },
            
            new Permission { Code = "Contracts.View", NameAr = "عرض العقود", Module = "HR", Group = "Contracts" },
            new Permission { Code = "Contracts.Create", NameAr = "إنشاء عقد", Module = "HR", Group = "Contracts" },
            new Permission { Code = "Contracts.Edit", NameAr = "تعديل عقد", Module = "HR", Group = "Contracts" },
            
            new Permission { Code = "Leaves.View", NameAr = "عرض الإجازات", Module = "HR", Group = "Leaves" },
            new Permission { Code = "Leaves.Create", NameAr = "طلب إجازة", Module = "HR", Group = "Leaves" },
            new Permission { Code = "Leaves.Approve", NameAr = "اعتماد الإجازات", Module = "HR", Group = "Leaves" },
            
            new Permission { Code = "Attendance.View", NameAr = "عرض الحضور", Module = "HR", Group = "Attendance" },
            new Permission { Code = "Attendance.Edit", NameAr = "تسجيل الحضور والغياب", Module = "HR", Group = "Attendance" },
            
            new Permission { Code = "Payroll.View", NameAr = "عرض مسيرات الرواتب", Module = "HR", Group = "Payroll" },
            new Permission { Code = "Payroll.Create", NameAr = "إنشاء مسير رواتب", Module = "HR", Group = "Payroll" },
            new Permission { Code = "Payroll.Post", NameAr = "اعتماد وترحيل الرواتب", Module = "HR", Group = "Payroll" },

            // Dashboard
            new Permission { Code = "Dashboard.View", NameAr = "عرض لوحة التحكم", Module = "System", Group = "Dashboard" },

            // Inventory Module - Master Data
            new Permission { Code = "ItemCategories.View", NameAr = "عرض تصنيفات الأصناف", Module = "Inventory", Group = "ItemCategories" },
            new Permission { Code = "ItemCategories.Create", NameAr = "إضافة تصنيف", Module = "Inventory", Group = "ItemCategories" },
            new Permission { Code = "ItemCategories.Edit", NameAr = "تعديل تصنيف", Module = "Inventory", Group = "ItemCategories" },
            new Permission { Code = "ItemCategories.Delete", NameAr = "حذف تصنيف", Module = "Inventory", Group = "ItemCategories" },

            new Permission { Code = "UnitsOfMeasure.View", NameAr = "عرض وحدات القياس", Module = "Inventory", Group = "UnitsOfMeasure" },
            new Permission { Code = "UnitsOfMeasure.Create", NameAr = "إضافة وحدة قياس", Module = "Inventory", Group = "UnitsOfMeasure" },
            new Permission { Code = "UnitsOfMeasure.Edit", NameAr = "تعديل وحدة قياس", Module = "Inventory", Group = "UnitsOfMeasure" },
            new Permission { Code = "UnitsOfMeasure.Delete", NameAr = "حذف وحدة قياس", Module = "Inventory", Group = "UnitsOfMeasure" },

            new Permission { Code = "Warehouses.View", NameAr = "عرض المستودعات", Module = "Inventory", Group = "Warehouses" },
            new Permission { Code = "Warehouses.Create", NameAr = "إضافة مستودع", Module = "Inventory", Group = "Warehouses" },
            new Permission { Code = "Warehouses.Edit", NameAr = "تعديل مستودع", Module = "Inventory", Group = "Warehouses" },
            new Permission { Code = "Warehouses.Delete", NameAr = "حذف مستودع", Module = "Inventory", Group = "Warehouses" },

            new Permission { Code = "Items.View", NameAr = "عرض الأصناف", Module = "Inventory", Group = "Items" },
            new Permission { Code = "Items.Create", NameAr = "إضافة صنف", Module = "Inventory", Group = "Items" },
            new Permission { Code = "Items.Edit", NameAr = "تعديل صنف", Module = "Inventory", Group = "Items" },
            new Permission { Code = "Items.Delete", NameAr = "حذف صنف", Module = "Inventory", Group = "Items" },

            // Inventory Module - Movements
            new Permission { Code = "GoodsReceipt.View", NameAr = "عرض أذونات الاستلام", Module = "Inventory", Group = "GoodsReceipt" },
            new Permission { Code = "GoodsReceipt.Create", NameAr = "إنشاء إذن استلام", Module = "Inventory", Group = "GoodsReceipt" },
            new Permission { Code = "GoodsReceipt.Approve", NameAr = "اعتماد إذن استلام", Module = "Inventory", Group = "GoodsReceipt" },

            new Permission { Code = "GoodsIssue.View", NameAr = "عرض أذونات الصرف", Module = "Inventory", Group = "GoodsIssue" },
            new Permission { Code = "GoodsIssue.Create", NameAr = "إنشاء إذن صرف", Module = "Inventory", Group = "GoodsIssue" },
            new Permission { Code = "GoodsIssue.Approve", NameAr = "اعتماد إذن صرف", Module = "Inventory", Group = "GoodsIssue" },

            new Permission { Code = "StockTransfer.View", NameAr = "عرض التحويلات", Module = "Inventory", Group = "StockTransfer" },
            new Permission { Code = "StockTransfer.Create", NameAr = "إنشاء تحويل", Module = "Inventory", Group = "StockTransfer" },
            new Permission { Code = "StockTransfer.Accept", NameAr = "قبول تحويل وارد", Module = "Inventory", Group = "StockTransfer" },
            new Permission { Code = "StockTransfer.Reject", NameAr = "رفض تحويل وارد", Module = "Inventory", Group = "StockTransfer" },

            new Permission { Code = "InventoryAdjustment.View", NameAr = "عرض التسويات الجردية", Module = "Inventory", Group = "InventoryAdjustment" },
            new Permission { Code = "InventoryAdjustment.Create", NameAr = "إنشاء تسوية جردية", Module = "Inventory", Group = "InventoryAdjustment" },
            new Permission { Code = "InventoryAdjustment.Approve", NameAr = "اعتماد تسوية جردية", Module = "Inventory", Group = "InventoryAdjustment" },

            new Permission { Code = "PurchaseReturn.View", NameAr = "عرض مرتد المشتريات", Module = "Inventory", Group = "PurchaseReturn" },
            new Permission { Code = "PurchaseReturn.Create", NameAr = "إنشاء مرتد مشتريات", Module = "Inventory", Group = "PurchaseReturn" },
            new Permission { Code = "PurchaseReturn.Approve", NameAr = "اعتماد مرتد مشتريات", Module = "Inventory", Group = "PurchaseReturn" },

            new Permission { Code = "SalesReturn.View", NameAr = "عرض مرتد المبيعات", Module = "Inventory", Group = "SalesReturn" },
            new Permission { Code = "SalesReturn.Create", NameAr = "إنشاء مرتد مبيعات", Module = "Inventory", Group = "SalesReturn" },
            new Permission { Code = "SalesReturn.Approve", NameAr = "اعتماد مرتد مبيعات", Module = "Inventory", Group = "SalesReturn" },

            new Permission { Code = "OpeningBalance.View", NameAr = "عرض الأرصدة الافتتاحية", Module = "Inventory", Group = "OpeningBalance" },
            new Permission { Code = "OpeningBalance.Create", NameAr = "إنشاء رصيد افتتاحي", Module = "Inventory", Group = "OpeningBalance" },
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
            new Permission { Code = "InventoryReports.View", NameAr = "عرض تقارير المخزون", Module = "Inventory", Group = "InventoryReports" },

            // POS Permissions
            new Permission { Code = "POS.View", NameAr = "عرض إعدادات POS", Module = "POS", Group = "POSSettings" },
            new Permission { Code = "POS.Manage", NameAr = "إدارة إعدادات POS", Module = "POS", Group = "POSSettings" },
            new Permission { Code = "POS.Session.Open", NameAr = "فتح وردية", Module = "POS", Group = "POSSessions" },
            new Permission { Code = "POS.Session.Close", NameAr = "إغلاق وردية", Module = "POS", Group = "POSSessions" },
            new Permission { Code = "POS.Order.Create", NameAr = "إنشاء فاتورة بيع", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "POS.Order.Refund", NameAr = "إنشاء مرتجع", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "POS.Order.Cancel", NameAr = "إلغاء فاتورة", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "POS.Order.Discount", NameAr = "منح خصومات", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "POS.Cash.Movement", NameAr = "حركات نقدية", Module = "POS", Group = "POSCash" },
            new Permission { Code = "POS.Cash.Drop", NameAr = "توريد نقدية", Module = "POS", Group = "POSCash" },
            new Permission { Code = "POS.Report.View", NameAr = "عرض تقارير POS", Module = "POS", Group = "POSReports" },
            new Permission { Code = "POS.Debt.Collect", NameAr = "تحصيل ديون للعميل", Module = "POS", Group = "POSPayments" },
            new Permission { Code = "POS.CreditSale", NameAr = "بيع آجل", Module = "POS", Group = "POSOrders" },
            
            // POS Controller Policies Permissions
            new Permission { Code = "PosConfig.View", NameAr = "عرض إعدادات نقاط البيع", Module = "POS", Group = "POSSettings" },
            new Permission { Code = "PosConfig.Create", NameAr = "إنشاء إعدادات نقاط البيع", Module = "POS", Group = "POSSettings" },
            new Permission { Code = "PosConfig.Edit", NameAr = "تعديل إعدادات نقاط البيع", Module = "POS", Group = "POSSettings" },
            new Permission { Code = "PosSession.View", NameAr = "عرض ورديات نقاط البيع", Module = "POS", Group = "POSSessions" },
            new Permission { Code = "PosSession.Open", NameAr = "فتح وردية نقاط البيع", Module = "POS", Group = "POSSessions" },
            new Permission { Code = "PosSession.Close", NameAr = "إغلاق وردية نقاط البيع", Module = "POS", Group = "POSSessions" },
            new Permission { Code = "PosSession.HardClose", NameAr = "إغلاق نهائي لوردية نقاط البيع", Module = "POS", Group = "POSSessions" },
            new Permission { Code = "PosOrder.View", NameAr = "عرض فواتير نقاط البيع", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "PosOrder.Create", NameAr = "إنشاء فاتورة نقاط البيع", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "PosOrder.Refund", NameAr = "مرتجع فواتير نقاط البيع", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "PosOrder.Edit", NameAr = "تعديل فواتير نقاط البيع", Module = "POS", Group = "POSOrders" },
            new Permission { Code = "PosCash.Move", NameAr = "تسجيل حركة نقدية بنقاط البيع", Module = "POS", Group = "POSCash" },
            new Permission { Code = "PosCash.Drop", NameAr = "تسجيل توريد نقدي بنقاط البيع", Module = "POS", Group = "POSCash" },
            new Permission { Code = "PosCash.Collect", NameAr = "تحصيل ديون بنقاط البيع", Module = "POS", Group = "POSCash" },
            
            // PriceLists & PaymentMethods Permissions
            new Permission { Code = "PriceLists.View", NameAr = "عرض قوائم الأسعار", Module = "Inventory", Group = "PriceLists" },
            new Permission { Code = "PriceLists.Manage", NameAr = "إدارة قوائم الأسعار", Module = "Inventory", Group = "PriceLists" },
            new Permission { Code = "PaymentMethods.View", NameAr = "عرض طرق الدفع", Module = "Accounting", Group = "PaymentMethods" },
            new Permission { Code = "PaymentMethods.Manage", NameAr = "إدارة طرق الدفع", Module = "Accounting", Group = "PaymentMethods" },

            // Sales Module Permissions
            new Permission { Code = "SalesSettings.View", NameAr = "عرض إعدادات المبيعات والتوجيه المحاسبي", Module = "Sales", Group = "SalesSettings" },
            new Permission { Code = "SalesSettings.Edit", NameAr = "تعديل إعدادات المبيعات والتوجيه المحاسبي", Module = "Sales", Group = "SalesSettings" },
            
            new Permission { Code = "SalesQuotes.View", NameAr = "عرض عروض الأسعار", Module = "Sales", Group = "SalesQuotes" },
            new Permission { Code = "SalesQuotes.Create", NameAr = "إنشاء عرض سعر", Module = "Sales", Group = "SalesQuotes" },
            new Permission { Code = "SalesQuotes.Edit", NameAr = "تعديل عرض سعر", Module = "Sales", Group = "SalesQuotes" },
            new Permission { Code = "SalesQuotes.Delete", NameAr = "حذف عرض سعر", Module = "Sales", Group = "SalesQuotes" },
            
            new Permission { Code = "SalesInvoices.View", NameAr = "عرض فواتير المبيعات", Module = "Sales", Group = "SalesInvoices" },
            new Permission { Code = "SalesInvoices.Create", NameAr = "إنشاء فاتورة مبيعات", Module = "Sales", Group = "SalesInvoices" },
            new Permission { Code = "SalesInvoices.Edit", NameAr = "تعديل فاتورة مبيعات", Module = "Sales", Group = "SalesInvoices" },
            new Permission { Code = "SalesInvoices.Delete", NameAr = "حذف فاتورة مبيعات", Module = "Sales", Group = "SalesInvoices" },
            new Permission { Code = "SalesInvoices.Post", NameAr = "اعتماد وترحيل فاتورة مبيعات", Module = "Sales", Group = "SalesInvoices" },
            
            new Permission { Code = "Installments.View", NameAr = "عرض حركات الأقساط", Module = "Sales", Group = "Installments" },
            new Permission { Code = "Installments.Manage", NameAr = "إدارة وجدولة الأقساط", Module = "Sales", Group = "Installments" },
            new Permission { Code = "Installments.Collect", NameAr = "تحصيل الأقساط", Module = "Sales", Group = "Installments" },
            
            new Permission { Code = "Clearing.View", NameAr = "عرض حركات المقاصة", Module = "Sales", Group = "Clearing" },
            new Permission { Code = "Clearing.Create", NameAr = "تسجيل حركة مقاصة مع مورد", Module = "Sales", Group = "Clearing" },
            
            new Permission { Code = "TradeIn.View", NameAr = "عرض حركات المقايضة والمستعمل", Module = "Sales", Group = "TradeIn" },
            new Permission { Code = "TradeIn.Create", NameAr = "تسجيل شراء جهاز مستعمل", Module = "Sales", Group = "TradeIn" },
            
            new Permission { Code = "Sales.DebtReport.View", NameAr = "عرض تقرير أعمار ديون المبيعات", Module = "Sales", Group = "SalesReports" },
            new Permission { Code = "Sales.ViewCostAndProfit", NameAr = "عرض تكاليف ومربحية المبيعات", Module = "Sales", Group = "SalesReports" },
        };

        var existingPermissions = context.Permissions.ToDictionary(p => p.Code);
        var addedPermissions = new List<Permission>();
        foreach (var perm in permissions)
        {
            if (!existingPermissions.TryGetValue(perm.Code, out var existing))
            {
                context.Permissions.Add(perm);
                addedPermissions.Add(perm);
            }
            else
            {
                if (existing.NameAr != perm.NameAr)
                {
                    existing.NameAr = perm.NameAr;
                }
            }
        }
        context.SaveChanges();
        if (addedPermissions.Any())
        {
            
            // Auto-assign new permissions to System Admin role
            var sysAdminRole = context.AppRoles.FirstOrDefault(r => r.IsSystem);
            if (sysAdminRole != null)
            {
                foreach (var perm in addedPermissions)
                {
                    if (!context.RolePermissions.Any(rp => rp.RoleId == sysAdminRole.Id && rp.PermissionId == perm.Id))
                    {
                        context.RolePermissions.Add(new RolePermission { RoleId = sysAdminRole.Id, PermissionId = perm.Id });
                    }
                }
                context.SaveChanges();
            }
        }

        // Seed Roles and Admin User
        var adminRole = context.AppRoles.FirstOrDefault(r => r.IsSystem);
        if (adminRole == null)
        {
            adminRole = new AppRole
            {
                NameAr = "مدير النظام",
                NameEn = "System Admin",
                Description = "له كافة الصلاحيات على النظام",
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
        }
        else
        {
            if (adminRole.NameAr != "مدير النظام")
            {
                adminRole.NameAr = "مدير النظام";
                adminRole.Description = "له كافة الصلاحيات على النظام";
            }
        }
 
        var adminUser = context.AppUsers.FirstOrDefault(u => u.Username == "admin");
        if (adminUser == null)
        {
            adminUser = new AppUser
            {
                Username = "admin",
                FullNameAr = "مدير النظام",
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
        else
        {
            if (adminUser.FullNameAr != "مدير النظام")
            {
                adminUser.FullNameAr = "مدير النظام";
            }
        }
        context.SaveChanges();



        // Seed default Payment Methods
        var bank = context.Banks.FirstOrDefault();
        if (bank == null)
        {
            // Create default bank account
            var assetsAccount = context.Accounts.FirstOrDefault(a => a.AccountCode == "1");
            var mainBankAccount = context.Accounts.FirstOrDefault(a => a.AccountCode == "1101") 
                ?? new Account
                {
                    AccountCode = "1101",
                    AccountNameAr = "الحساب الجاري بالمصرف الرئيسي",
                    AccountNameEn = "Main Bank Current Account",
                    AccountType = AccountType.Asset,
                    AccountNature = AccountNature.Debit,
                    Level = 2,
                    IsSummary = false,
                    ParentAccountId = assetsAccount?.Id,
                    CreatedAt = DateTime.UtcNow
                };

            if (mainBankAccount.Id == 0)
            {
                context.Accounts.Add(mainBankAccount);
                context.SaveChanges();
            }

            bank = new Bank
            {
                NameAr = "المصرف الرئيسي",
                NameEn = "Main Bank",
                AccountNumber = "001-123456-001",
                IsActive = true,
                AccountId = mainBankAccount.Id,
                CreatedAt = DateTime.UtcNow
            };
            context.Banks.Add(bank);
            context.SaveChanges();
        }

        var defaultPaymentMethods = new List<ERPSystem.Domain.POS.Entities.PaymentMethod>
        {
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "CASH",
                NameAr = "نقدي",
                NameEn = "Cash",
                Type = PaymentMethodType.Cash,
                IsActive = true,
                RequiresReference = false,
                AllowRefund = true,
                CreatedAt = DateTime.UtcNow
            },
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "CARD",
                NameAr = "بطاقة مصرفية",
                NameEn = "Bank Card",
                Type = PaymentMethodType.BankCard,
                IsActive = true,
                RequiresReference = true,
                AllowRefund = true,
                BankId = bank.Id,
                CreatedAt = DateTime.UtcNow
            },
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "SADAD",
                NameAr = "سداد",
                NameEn = "SADAD",
                Type = PaymentMethodType.BankCard,
                IsActive = true,
                RequiresReference = true,
                AllowRefund = true,
                BankId = bank.Id,
                CreatedAt = DateTime.UtcNow
            },
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "MOBICASH",
                NameAr = "موبي كاش",
                NameEn = "MobiCash",
                Type = PaymentMethodType.BankCard,
                IsActive = true,
                RequiresReference = true,
                AllowRefund = true,
                BankId = bank.Id,
                CreatedAt = DateTime.UtcNow
            },
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "ADFALI",
                NameAr = "ادفع لي",
                NameEn = "Adfali",
                Type = PaymentMethodType.BankCard,
                IsActive = true,
                RequiresReference = true,
                AllowRefund = true,
                BankId = bank.Id,
                CreatedAt = DateTime.UtcNow
            },
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "TADAWUL",
                NameAr = "تداول",
                NameEn = "Tadawul",
                Type = PaymentMethodType.BankCard,
                IsActive = true,
                RequiresReference = true,
                AllowRefund = true,
                BankId = bank.Id,
                CreatedAt = DateTime.UtcNow
            },
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "DIRECT_TRANSFER",
                NameAr = "التحويل المباشر",
                NameEn = "Direct Transfer",
                Type = PaymentMethodType.BankTransfer,
                IsActive = true,
                RequiresReference = true,
                AllowRefund = true,
                BankId = bank.Id,
                CreatedAt = DateTime.UtcNow
            },
            new ERPSystem.Domain.POS.Entities.PaymentMethod
            {
                Code = "CHECK",
                NameAr = "شيك مصدق",
                NameEn = "Certified Check",
                Type = PaymentMethodType.BankTransfer,
                IsActive = true,
                RequiresReference = true,
                AllowRefund = true,
                BankId = bank.Id,
                CreatedAt = DateTime.UtcNow
            }
        };

        var existingMethods = context.PaymentMethods.ToDictionary(pm => pm.Code);
        foreach (var pm in defaultPaymentMethods)
        {
            if (!existingMethods.TryGetValue(pm.Code, out var existing))
            {
                context.PaymentMethods.Add(pm);
            }
            else
            {
                if (existing.BankId == null && pm.BankId != null)
                {
                    existing.BankId = pm.BankId;
                }
            }
        }
        context.SaveChanges();
    }
}

