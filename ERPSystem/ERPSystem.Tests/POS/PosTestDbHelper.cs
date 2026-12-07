using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Infrastructure.Data;
using ERPSystem.Tests.Accounting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ERPSystem.Tests.POS;

public static class PosTestDbHelper
{
    public static ERPDbContext CreateContext(string? dbName = null)
    {
        var ctx = AccountingTestDbHelper.CreateContext(dbName);
        SeedPosData(ctx);
        return ctx;
    }

    private static void SeedPosData(ERPDbContext ctx)
    {
        // Additional POS accounts beyond AccountingTestDbHelper
        ctx.Accounts.AddRange(
            new Account { Id = 1106, AccountCode = "1106", AccountNameAr = "العهدة النقدية", AccountNameEn = "Petty Cash", ParentAccountId = 2, AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 3, IsSummary = false, IsActive = true },
            new Account { Id = 2103, AccountCode = "2103", AccountNameAr = "ضريبة القيمة المضافة المستحقة", AccountNameEn = "VAT Payable", ParentAccountId = 20, AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 2, IsSummary = false, IsActive = true },
            new Account { Id = 4102, AccountCode = "4102", AccountNameAr = "خصم مسموح به", AccountNameEn = "Sales Discount", ParentAccountId = 40, AccountType = AccountType.Revenue, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = true },
            new Account { Id = 5203, AccountCode = "5203", AccountNameAr = "فروقات الصندوق", AccountNameEn = "Cash Over/Short", ParentAccountId = 50, AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = true },
            new Account { Id = 5204, AccountCode = "5204", AccountNameAr = "عمولات مصرفية", AccountNameEn = "Bank Fees", ParentAccountId = 50, AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 2, IsSummary = false, IsActive = true }
        );

        ctx.SystemSettings.AddRange(
            new SystemSetting { Key = "POSRevenueAccountId", Value = "4101", Group = "POS" },
            new SystemSetting { Key = "POSTaxAccountId", Value = "2103", Group = "POS" },
            new SystemSetting { Key = "CashDifferenceAccountId", Value = "5203", Group = "POS" },
            new SystemSetting { Key = "PettyCashAccountId", Value = "1106", Group = "POS" },
            new SystemSetting { Key = "MainSafeAccountId", Value = "1101", Group = "POS" },
            new SystemSetting { Key = "BankFeesAccountId", Value = "5204", Group = "POS" },
            new SystemSetting { Key = "EnableTax", Value = "true", Group = "POS" },
            new SystemSetting { Key = "CurrencyFractionDigits", Value = "3", Group = "General" }
        );

        // Roles, Permissions & Users
        var permCreate = new Permission { Id = 1001, Code = "PosOrder.Create", NameAr = "إنشاء فاتورة POS", Module = "POS", Group = "POS" };
        var permHardClose = new Permission { Id = 1002, Code = "PosSession.HardClose", NameAr = "ترحيل وردية POS", Module = "POS", Group = "POS" };
        var permDiscount = new Permission { Id = 1003, Code = "PosOrder.Discount", NameAr = "خصم POS", Module = "POS", Group = "POS" };
        ctx.Permissions.AddRange(permCreate, permHardClose, permDiscount);

        var cashierRole = new AppRole { Id = 1, NameAr = "كاشير", NameEn = "Cashier" };
        var supervisorRole = new AppRole { Id = 2, NameAr = "مشرف مبيعات", NameEn = "POS Supervisor" };
        ctx.AppRoles.AddRange(cashierRole, supervisorRole);

        ctx.RolePermissions.AddRange(
            new RolePermission { Id = 1, RoleId = 1, PermissionId = 1001, Role = cashierRole, Permission = permCreate },
            new RolePermission { Id = 2, RoleId = 2, PermissionId = 1002, Role = supervisorRole, Permission = permHardClose },
            new RolePermission { Id = 3, RoleId = 2, PermissionId = 1003, Role = supervisorRole, Permission = permDiscount }
        );

        var cashierUser = new AppUser
        {
            Id = 1,
            Username = "cashier1",
            FullNameAr = "أحمد الكاشير",
            Email = "cashier1@erp.local",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pass123"),
            PosPinHash = BCrypt.Net.BCrypt.HashPassword("1111"), // non-supervisor PIN
            IsActive = true
        };
        cashierUser.Roles.Add(cashierRole);

        var supervisorUser = new AppUser
        {
            Id = 2,
            Username = "supervisor1",
            FullNameAr = "خالد المشرف",
            Email = "supervisor1@erp.local",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("pass123"),
            PosPinHash = BCrypt.Net.BCrypt.HashPassword("2580"),
            IsActive = true
        };
        supervisorUser.Roles.Add(supervisorRole);
        ctx.AppUsers.AddRange(cashierUser, supervisorUser);

        // Configure Customer 1 with CreditLimit and LinkedVendor 1 (clearing partner)
        var cust1 = ctx.Customers.Find(1)!;
        cust1.CreditLimit = 100m;
        cust1.LinkedVendorId = 1;

        var cust2 = ctx.Customers.Find(2)!;
        cust2.CreditLimit = 500m;
        cust2.LinkedVendorId = null;

        // Units, Categories, Warehouses, PriceList
        var uomPcs = new UnitOfMeasure { Id = 1, Code = "PCS", NameAr = "قطعة", NameEn = "Piece" };
        var uomBox = new UnitOfMeasure { Id = 2, Code = "BOX", NameAr = "صندوق", NameEn = "Box" };
        ctx.UnitsOfMeasure.AddRange(uomPcs, uomBox);

        ctx.ItemCategories.Add(new ItemCategory { Id = 1, Code = "CAT-1", NameAr = "إلكترونيات ومواد", NameEn = "General" });

        var wh1 = new Warehouse { Id = 1, Code = "WH-01", NameAr = "المستودع الرئيسي", NameEn = "Main WH", IsActive = true, InventoryAccountId = 1105 };
        var wh2 = new Warehouse { Id = 2, Code = "WH-02", NameAr = "مستودع الفرع", NameEn = "Branch WH", IsActive = true, InventoryAccountId = 1105 };
        ctx.Warehouses.AddRange(wh1, wh2);

        var priceList = new PriceList { Id = 1, Code = "PL-POS", NameAr = "قائمة أسعار نقاط البيع", NameEn = "POS Retail", IsActive = true, IsDefault = true };
        ctx.PriceLists.Add(priceList);

        // Items
        var itemStd = new Item { Id = 1, ItemCode = "ITM-001", NameAr = "صنف قياسي", NameEn = "Standard Item", Barcode = "6280001000011", CategoryId = 1, PrimaryUOMId = 1, CurrentCost = 10m, TrackInventory = true, IsActive = true };
        var itemSvc = new Item { Id = 2, ItemCode = "SRV-001", NameAr = "خدمة صيانة", NameEn = "Maintenance Service", Barcode = "6280001000028", CategoryId = 1, PrimaryUOMId = 1, CurrentCost = 0m, TrackInventory = false, ItemType = ItemType.Service, IsActive = true };
        var itemUom = new Item { Id = 3, ItemCode = "UOM-001", NameAr = "مياه معبأة", NameEn = "Bottled Water", Barcode = "6280001000035", CategoryId = 1, PrimaryUOMId = 1, SecondaryUOMId = 2, ConversionFactor = 12m, CurrentCost = 5m, TrackInventory = true, IsActive = true };
        var itemBatch = new Item { Id = 4, ItemCode = "BAT-001", NameAr = "دواء صلاحية", NameEn = "Batch Item", Barcode = "6280001000042", CategoryId = 1, PrimaryUOMId = 1, CurrentCost = 8m, TrackInventory = true, IsBatchTracked = true, IsActive = true };
        var itemSerial = new Item { Id = 5, ItemCode = "SER-001", NameAr = "جهاز سيريال", NameEn = "Serial Device", Barcode = "6280001000059", CategoryId = 1, PrimaryUOMId = 1, CurrentCost = 50m, TrackInventory = true, IsSerialTracked = true, IsActive = true };
        ctx.Items.AddRange(itemStd, itemSvc, itemUom, itemBatch, itemSerial);

        ctx.ItemBarcodes.Add(new ItemBarcode { Id = 1, ItemId = 1, Barcode = "ALT-1001" });

        ctx.PriceListItems.AddRange(
            new PriceListItem { Id = 1, PriceListId = 1, ItemId = 1, UnitPrice = 20m },
            new PriceListItem { Id = 2, PriceListId = 1, ItemId = 2, UnitPrice = 30m },
            new PriceListItem { Id = 3, PriceListId = 1, ItemId = 3, UnitPrice = 10m },
            new PriceListItem { Id = 4, PriceListId = 1, ItemId = 4, UnitPrice = 15m },
            new PriceListItem { Id = 5, PriceListId = 1, ItemId = 5, UnitPrice = 100m }
        );

        ctx.ItemWarehouseBalances.AddRange(
            new ItemWarehouseBalance { Id = 1, ItemId = 1, WarehouseId = 1, Quantity = 100m, AverageCost = 10m, TotalValue = 1000m },
            new ItemWarehouseBalance { Id = 2, ItemId = 1, WarehouseId = 2, Quantity = 50m, AverageCost = 10m, TotalValue = 500m },
            new ItemWarehouseBalance { Id = 3, ItemId = 3, WarehouseId = 1, Quantity = 120m, AverageCost = 5m, TotalValue = 600m },
            new ItemWarehouseBalance { Id = 4, ItemId = 4, WarehouseId = 1, Quantity = 15m, AverageCost = 8m, TotalValue = 120m },
            new ItemWarehouseBalance { Id = 5, ItemId = 5, WarehouseId = 1, Quantity = 3m, AverageCost = 50m, TotalValue = 150m }
        );

        var batch1 = new ItemBatch { Id = 1, ItemId = 4, BatchNumber = "B-SOON", ExpiryDate = DateTime.UtcNow.AddDays(10), IsActive = true };
        var batch2 = new ItemBatch { Id = 2, ItemId = 4, BatchNumber = "B-LATER", ExpiryDate = DateTime.UtcNow.AddDays(60), IsActive = true };
        ctx.ItemBatches.AddRange(batch1, batch2);

        ctx.ItemBatchBalances.AddRange(
            new ItemBatchBalance { Id = 1, ItemBatchId = 1, WarehouseId = 1, Quantity = 5m },
            new ItemBatchBalance { Id = 2, ItemBatchId = 2, WarehouseId = 1, Quantity = 10m }
        );

        ctx.ItemSerials.AddRange(
            new ItemSerial { Id = 1, ItemId = 5, WarehouseId = 1, SerialNumber = "SN-001", Status = ItemSerialStatus.Available, Cost = 50m },
            new ItemSerial { Id = 2, ItemId = 5, WarehouseId = 1, SerialNumber = "SN-002", Status = ItemSerialStatus.Available, Cost = 50m },
            new ItemSerial { Id = 3, ItemId = 5, WarehouseId = 1, SerialNumber = "SN-003", Status = ItemSerialStatus.Available, Cost = 50m }
        );

        // Payment Methods
        var pmCash = new ERPSystem.Domain.POS.Entities.PaymentMethod { Id = 1, Code = "CASH", NameAr = "نقدي", Type = PaymentMethodType.Cash, AccountId = 1101, SafeId = 1, IsActive = true };
        var pmVisa = new ERPSystem.Domain.POS.Entities.PaymentMethod { Id = 2, Code = "VISA", NameAr = "بطاقة فيزا", Type = PaymentMethodType.BankCard, AccountId = 1102, BankId = 1, AdjustmentRate = 1.5m, RequiresReference = true, IsActive = true };
        var pmCredit = new ERPSystem.Domain.POS.Entities.PaymentMethod { Id = 3, Code = "CREDIT", NameAr = "آجل", Type = PaymentMethodType.Credit, AccountId = 1104, IsActive = true };
        var pmClearing = new ERPSystem.Domain.POS.Entities.PaymentMethod { Id = 4, Code = "CLEARING", NameAr = "مقاصة عميل/مورد", Type = PaymentMethodType.Other, IsActive = true };
        ctx.PaymentMethods.AddRange(pmCash, pmVisa, pmCredit, pmClearing);

        // PosConfig
        var config = new PosConfig
        {
            Id = 1,
            Code = "POS-01",
            NameAr = "نقطة البيع الرئيسية",
            IsActive = true,
            IsMaster = true,
            DefaultWarehouseId = 1,
            AllowMultipleWarehouses = true,
            DefaultPriceListId = 1,
            CashPaymentMethodId = 1,
            RevenueAccountId = 4101,
            CostOfGoodsAccountId = 5101,
            InventoryAccountId = 1105,
            TaxAccountId = 2103,
            DiscountAccountId = 4102,
            CustomerReceivableAccountId = 1104,
            SafeId = 1,
            EnableTax = true,
            TaxRate = 0.15m,
            TaxInclusive = false,
            AllowNegativeInventory = false,
            AllowCreditSale = true,
            RequireCustomerForCredit = true,
            RefundDaysLimit = 30,
            PrinterWidth = 80
        };
        ctx.PosConfigs.Add(config);

        ctx.PosConfigWarehouses.AddRange(
            new PosConfigWarehouse { Id = 1, PosConfigId = 1, WarehouseId = 1 },
            new PosConfigWarehouse { Id = 2, PosConfigId = 1, WarehouseId = 2 }
        );

        ctx.PosConfigPaymentMethods.AddRange(
            new PosConfigPaymentMethod { Id = 1, PosConfigId = 1, PaymentMethodId = 1, SortOrder = 1, IsDefault = true },
            new PosConfigPaymentMethod { Id = 2, PosConfigId = 1, PaymentMethodId = 2, SortOrder = 2 },
            new PosConfigPaymentMethod { Id = 3, PosConfigId = 1, PaymentMethodId = 3, SortOrder = 3 },
            new PosConfigPaymentMethod { Id = 4, PosConfigId = 1, PaymentMethodId = 4, SortOrder = 4 }
        );

        ctx.SaveChanges();
    }

    public static int OpenDefaultSession(ERPDbContext ctx, decimal openingBalance = 100m, int userId = 1)
    {
        var handler = new ERPSystem.Application.POS.Commands.OpenSessionCommandHandler(ctx);
        return handler.Handle(new ERPSystem.Application.POS.Commands.OpenSessionCommand
        {
            PosConfigId = 1,
            OpenedByUserId = userId,
            OpeningBalance = openingBalance
        }, default).GetAwaiter().GetResult();
    }
}
