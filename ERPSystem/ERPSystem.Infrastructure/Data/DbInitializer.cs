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
                new Account { AccountCode = "1", AccountNameAr = "الأصول", AccountNameEn = "Assets", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "2", AccountNameAr = "الخصوم", AccountNameEn = "Liabilities", AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "3", AccountNameAr = "حقوق الملكية", AccountNameEn = "Equity", AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "4", AccountNameAr = "الإيرادات", AccountNameEn = "Revenues", AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "5", AccountNameAr = "المصروفات", AccountNameEn = "Expenses", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow }
            };
            context.Accounts.AddRange(accounts);
            context.SaveChanges();
        }

        // Seed currencies if none exist
        if (!context.Currencies.Any())
        {
            var currencies = new Currency[]
            {
                new Currency { Code = "LYD", NameAr = "دينار ليبي", NameEn = "Libyan Dinar", ExchangeRate = 1m, IsBaseCurrency = true, CreatedAt = DateTime.UtcNow },
                new Currency { Code = "USD", NameAr = "دولار أمريكي", NameEn = "US Dollar", ExchangeRate = 4.8m, IsBaseCurrency = false, CreatedAt = DateTime.UtcNow }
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

        // Seed System Settings
        if (!context.SystemSettings.Any())
        {
            var settings = new SystemSetting[]
            {
                new SystemSetting { Key = "CompanyNameAr", Value = "شركة النظام الحديث", Group = "General" },
                new SystemSetting { Key = "CompanyNameEn", Value = "Modern System Co.", Group = "General" },
                new SystemSetting { Key = "LogoUrl", Value = "", Group = "General" },
                new SystemSetting { Key = "TaxNumber", Value = "300000000000003", Group = "General" },
                new SystemSetting { Key = "CRNumber", Value = "1010000000", Group = "General" },
                new SystemSetting { Key = "DefaultCurrency", Value = "LYD", Group = "Accounting" },
                new SystemSetting { Key = "EnableAuditLog", Value = "true", Group = "Security" },
                new SystemSetting { Key = "RequirePasswordComplexity", Value = "false", Group = "Security" },
                new SystemSetting { Key = "ReportHeader", Value = "رأس التقرير الافتراضي", Group = "Printing" },
                new SystemSetting { Key = "ReportFooter", Value = "تذييل التقرير الافتراضي", Group = "Printing" },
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
            new SystemSetting { Key = "InventoryCostingMethod", Value = "WeightedAverage", Group = "Inventory", Description = "طريقة تقييم المخزون" },
            new SystemSetting { Key = "DefaultInventoryAccountId", Value = "", Group = "Inventory", Description = "حساب المخزون الافتراضي" },
            new SystemSetting { Key = "DefaultCOGSAccountId", Value = "", Group = "Inventory", Description = "حساب تكلفة البضاعة المباعة" },
            new SystemSetting { Key = "InventoryLossAccountId", Value = "", Group = "Inventory", Description = "حساب خسائر المخزون" },
            new SystemSetting { Key = "InventoryGainAccountId", Value = "", Group = "Inventory", Description = "حساب مكاسب المخزون" },
            new SystemSetting { Key = "OpeningBalanceAccountId", Value = "", Group = "Inventory", Description = "حساب الأرصدة الافتتاحية" },
            new SystemSetting { Key = "GoodsInTransitAccountId", Value = "", Group = "Inventory", Description = "حساب بضاعة في الطريق" },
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
                new UnitOfMeasure { Code = "PCS", NameAr = "حبة", NameEn = "Piece", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "KG",  NameAr = "كيلوجرام", NameEn = "Kilogram", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "BOX", NameAr = "صندوق", NameEn = "Box", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "M",   NameAr = "متر", NameEn = "Meter", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "L",   NameAr = "لتر", NameEn = "Liter", CreatedAt = DateTime.UtcNow },
                new UnitOfMeasure { Code = "TON", NameAr = "طن", NameEn = "Ton", CreatedAt = DateTime.UtcNow },
            });
            context.SaveChanges();
        }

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

            // Inventory Module - Reports
            new Permission { Code = "InventoryReports.View", NameAr = "عرض تقارير المخزون", Module = "Inventory", Group = "InventoryReports" },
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

            var adminUser = new AppUser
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
    }
}
