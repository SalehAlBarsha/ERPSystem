using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.HR.Payroll.Commands;
using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.Sales.Commands;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.Sales.Enums;
using ERPSystem.Domain.System.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Accounting;

public class CrossModuleAccountingTests
{
    [Fact]
    public async Task InventoryGoodsReceipt_WithVendor_ShouldTagVendorIdAndSyncVendorLedger()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.Warehouses.Add(new Warehouse { Id = 1, Code = "W1", NameAr = "مستودع 1", InventoryAccountId = 1105, IsActive = true });
        var mov = new InventoryMovement
        {
            Id = 1,
            MovementNumber = "GR-001",
            MovementType = MovementType.GoodsReceipt,
            MovementDate = new DateTime(2026, 5, 1),
            Description = "استلام بضاعة من مورد الشرق",
            WarehouseId = 1,
            VendorId = 1,
            Status = MovementStatus.Approved,
            Lines = new List<InventoryMovementLine>
            {
                new() { ItemId = 1, Quantity = 10, UnitCost = 50, TotalCost = 500 }
            }
        };
        ctx.InventoryMovements.Add(mov);
        await ctx.SaveChangesAsync();

        await InventoryJournalEntryHelper.CreateJournalEntry(ctx, mov, CancellationToken.None);

        var je = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == mov.JournalEntryId);
        je.Status.Should().Be(JournalEntryStatus.Posted);
        je.Lines.Should().Contain(l => l.VendorId == 1 && l.BaseCreditAmount == 500m);

        var vendor = await ctx.Vendors.FindAsync(1);
        vendor!.Balance.Should().Be(500m);
        (await ctx.VendorLedgers.CountAsync(vl => vl.VendorId == 1)).Should().Be(1);
    }

    [Fact]
    public async Task ClearingCommand_ShouldCreateBalancedBaseAmountsAndAvoidDoubleCountingWhenPosted()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var customer = await ctx.Customers.FindAsync(1);
        customer!.LinkedVendorId = 1;
        await ctx.SaveChangesAsync();

        var clearingHandler = new CreateClearingCommandHandler(ctx);

        var clearingId = await clearingHandler.Handle(new CreateClearingCommand
        {
            CustomerId = 1,
            VendorId = 1,
            Amount = 300m,
            Notes = "مقاصة"
        }, CancellationToken.None);

        var clearing = await ctx.ClearingTransactions.Include(c => c.JournalEntry).ThenInclude(j => j!.Lines).FirstAsync(c => c.Id == clearingId);
        var je = clearing.JournalEntry!;

        // Balanced Base Amounts!
        je.Lines.Sum(l => l.BaseDebitAmount).Should().Be(300m);
        je.Lines.Sum(l => l.BaseCreditAmount).Should().Be(300m);
        je.Lines.Should().Contain(l => l.VendorId == 1 && l.BaseDebitAmount == 300m);
        je.Lines.Should().Contain(l => l.CustomerId == 1 && l.BaseCreditAmount == 300m);

        var cust = await ctx.Customers.FindAsync(1);
        var vend = await ctx.Vendors.FindAsync(1);
        cust!.Balance.Should().Be(-300m);
        vend!.Balance.Should().Be(-300m);
        (await ctx.VendorLedgers.CountAsync(vl => vl.VendorId == 1)).Should().Be(1);

        // Posting the Draft JE must NOT double-count Customer.Balance or Vendor.Balance!
        var postHandler = new PostJournalEntryCommandHandler(ctx);
        await postHandler.Handle(new PostJournalEntryCommand { Id = je.Id }, CancellationToken.None);

        cust = await ctx.Customers.FindAsync(1);
        vend = await ctx.Vendors.FindAsync(1);
        cust!.Balance.Should().Be(-300m);
        vend!.Balance.Should().Be(-300m);
    }

    [Fact]
    public async Task ApprovePayrollCommand_ShouldRejectClosedFiscalPeriod()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.SystemSettings.AddRange(
            new SystemSetting { Key = "PayrollExpenseAccountId", Value = "5201", Group = "HR" },
            new SystemSetting { Key = "PayrollPayableAccountId", Value = "2101", Group = "HR" }
        );
        ctx.Departments.Add(new Department { Id = 1, NameAr = "المالية", Code = "D1" });
        ctx.Positions.Add(new Position { Id = 1, TitleAr = "محاسب" });
        ctx.Employees.Add(new Employee
        {
            Id = 1, EmployeeNumber = "E1", FirstNameAr = "أحمد", LastNameAr = "علي", DepartmentId = 1, PositionId = 1, CostCenterId = 2
        });

        var q1 = await ctx.FiscalPeriods.FindAsync(2);
        q1!.IsClosed = true;

        var payroll = new Payroll
        {
            Id = 1,
            PeriodName = "يناير 2026",
            FiscalPeriodId = 2,
            TotalNetSalary = 2000m,
            Status = PayrollStatus.Draft,
            Lines = new List<PayrollLine>
            {
                new() { Id = 1, EmployeeId = 1, BasicSalary = 2000m, NetSalary = 2000m }
            }
        };
        ctx.Payrolls.Add(payroll);
        await ctx.SaveChangesAsync();

        var handler = new ApprovePayrollCommandHandler(ctx);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(new ApprovePayrollCommand { PayrollId = 1, Username = "admin" }, CancellationToken.None));
    }

    [Fact]
    public async Task PosOrder_CreditLimitExceeded_ShouldThrow()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        var cust = await ctx.Customers.FindAsync(1);
        cust!.CreditLimit = 500m;
        cust.Balance = 400m;

        ctx.Warehouses.Add(new Warehouse { Id = 1, Code = "W1", NameAr = "مستودع", IsActive = true });
        ctx.PriceLists.Add(new PriceList { Id = 1, Code = "PL1", NameAr = "افتراضي", IsDefault = true, IsActive = true });
        ctx.PaymentMethods.Add(new Domain.POS.Entities.PaymentMethod { Id = 1, Code = "CASH", NameAr = "نقدي", Type = PaymentMethodType.Cash, SafeId = 1, IsActive = true });
        ctx.PosConfigs.Add(new PosConfig { Id = 1, Code = "POS1", NameAr = "نقطة 1", DefaultWarehouseId = 1, DefaultPriceListId = 1, CashPaymentMethodId = 1, AllowCreditSale = true, RequireCustomerForCredit = true, IsActive = true });
        ctx.PosSessions.Add(new PosSession { Id = 1, SessionNumber = "SESS-1", PosConfigId = 1, Status = PosSessionStatus.Open, OpenedAt = DateTime.UtcNow });
        await ctx.SaveChangesAsync();

        var handler = new CreateOrderCommandHandler(ctx);
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateOrderCommand
        {
            SessionId = 1,
            CustomerId = 1,
            Type = PosOrderType.CreditSale,
            SubTotal = 200m,
            TotalAmount = 200m,
            RemainingAmount = 200m
        }, CancellationToken.None));
    }

    [Fact]
    public async Task PosHardClose_WithDiscountDifferenceAndCashOut_ShouldProduceBalancedJournalEntry()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.Accounts.AddRange(
            new Account { Id = 4102, AccountCode = "4102", AccountNameAr = "خصم مبيعات", ParentAccountId = 40, AccountType = AccountType.Revenue, AccountNature = AccountNature.Debit, Level = 2, IsActive = true },
            new Account { Id = 2103, AccountCode = "2103", AccountNameAr = "ضريبة المبيعات", ParentAccountId = 20, AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 2, IsActive = true },
            new Account { Id = 5203, AccountCode = "5203", AccountNameAr = "عجز وزيادة الصندوق", ParentAccountId = 50, AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 2, IsActive = true }
        );
        ctx.SystemSettings.AddRange(
            new SystemSetting { Key = "CashDifferenceAccountId", Value = "5203", Group = "Accounting" },
            new SystemSetting { Key = "PettyCashAccountId", Value = "5201", Group = "Accounting" }
        );
        ctx.Warehouses.Add(new Warehouse { Id = 1, Code = "W1", NameAr = "مستودع", IsActive = true });
        ctx.PriceLists.Add(new PriceList { Id = 1, Code = "PL1", NameAr = "افتراضي", IsDefault = true, IsActive = true });
        ctx.Items.Add(new Item { Id = 1, ItemCode = "IT1", NameAr = "صنف 1", IsActive = true });
        var cashMethod = new Domain.POS.Entities.PaymentMethod { Id = 1, Code = "CASH", NameAr = "نقدي", Type = PaymentMethodType.Cash, SafeId = 1, IsActive = true };
        ctx.PaymentMethods.Add(cashMethod);
        ctx.PosConfigs.Add(new PosConfig
        {
            Id = 1, Code = "POS1", NameAr = "نقطة 1", DefaultWarehouseId = 1, DefaultPriceListId = 1,
            CashPaymentMethodId = 1, SafeId = 1, RevenueAccountId = 4101, CostOfGoodsAccountId = 5101,
            InventoryAccountId = 1105, TaxAccountId = 2103, DiscountAccountId = 4102,
            CustomerReceivableAccountId = 1104, CostCenterId = 2, IsActive = true
        });
        ctx.PosSessions.Add(new PosSession
        {
            Id = 1, SessionNumber = "SESS-HC", PosConfigId = 1, Status = PosSessionStatus.SoftClosed,
            OpenedAt = DateTime.UtcNow, Difference = -15m,
            CashMovements = new List<PosCashMovement>
            {
                new() { Id = 1, SessionId = 1, Type = PosCashMovementType.PettyCash, Amount = 40m, Reason = "نثريات", MovementDate = DateTime.UtcNow }
            },
            Orders = new List<PosOrder>
            {
                new()
                {
                    Id = 1, SessionId = 1, OrderNumber = "ORD-1", Status = PosOrderStatus.Completed, Type = PosOrderType.Sale,
                    SubTotal = 100m, DiscountAmount = 10m, TaxAmount = 0m, TotalAmount = 90m, PaidAmount = 90m,
                    Lines = new List<PosOrderLine> { new() { Id = 1, ItemId = 1, Quantity = 1m, UnitPrice = 100m, DiscountAmount = 10m, TaxAmount = 0m, UnitCost = 0m } }
                }
            }
        });
        ctx.PosPayments.Add(new PosPayment { Id = 1, OrderId = 1, SessionId = 1, PaymentMethodId = 1, Amount = 90m, Type = PosPaymentType.Payment, PaymentDate = DateTime.UtcNow });
        await ctx.SaveChangesAsync();

        await new HardCloseSessionCommandHandler(ctx).Handle(new HardCloseSessionCommand { SessionId = 1, ClosedByUserId = 1 }, CancellationToken.None);

        var session = await ctx.PosSessions.FindAsync(1);
        var je = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == session!.JournalEntryId);

        je.Lines.Sum(l => l.BaseDebitAmount).Should().Be(je.Lines.Sum(l => l.BaseCreditAmount));
        // Gross Revenue = 100 (no double-count!), Discount = 10, Difference = 15, PettyCash = 40 -> total = 165
        je.Lines.Where(l => l.AccountId == 4101).Sum(l => l.BaseCreditAmount).Should().Be(100m);
        je.Lines.Where(l => l.AccountId == 4102).Sum(l => l.BaseDebitAmount).Should().Be(10m);
        je.Lines.Where(l => l.AccountId == 5203).Sum(l => l.BaseDebitAmount).Should().Be(15m);
        je.Lines.Where(l => l.AccountId == 5201).Sum(l => l.BaseDebitAmount).Should().Be(40m);
    }

    [Fact]
    public async Task TradeInCashOut_ShouldCreateLinkedPaymentVoucherAndEnforceSafeRls()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.Branches.Add(new Branch { Id = 1, Code = "B1", NameAr = "فرع رئيسي", RevenueAccountId = 4101, CostOfGoodsAccountId = 5101, InventoryAccountId = 1105, IsActive = true });
        ctx.Warehouses.Add(new Warehouse { Id = 1, Code = "W1", NameAr = "مستودع", InventoryAccountId = 1105, IsActive = true });
        ctx.Items.Add(new Item { Id = 1, ItemCode = "DEV-1", NameAr = "جهاز مستعمل", IsSerialTracked = false, IsActive = true });
        await ctx.SaveChangesAsync();

        var handler = new CreateTradeInCommandHandler(ctx);

        // Unauthorized safe for non-admin
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => handler.Handle(new CreateTradeInCommand
        {
            CustomerId = 1, ItemId = 1, DestinationWarehouseId = 1, BranchId = 1, SafeId = 1,
            PurchasePrice = 450m, SettlementType = "CashOut", DeviceDescription = "مستعمل",
            CurrentUserId = "u-no-safe", IsAdmin = false
        }, CancellationToken.None));

        var tradeInId = await handler.Handle(new CreateTradeInCommand
        {
            CustomerId = 1, ItemId = 1, DestinationWarehouseId = 1, BranchId = 1, SafeId = 1,
            PurchasePrice = 450m, SettlementType = "CashOut", DeviceDescription = "مستعمل",
            IsAdmin = true
        }, CancellationToken.None);

        var tradeIn = await ctx.TradeInTransactions.FindAsync(tradeInId);
        var voucher = await ctx.Vouchers.Include(v => v.Lines).FirstOrDefaultAsync(v => v.JournalEntryId == tradeIn!.JournalEntryId);
        voucher.Should().NotBeNull();
        voucher!.VoucherType.Should().Be(VoucherType.Payment);
        voucher.SafeId.Should().Be(1);
        voucher.TotalAmount.Should().Be(450m);
    }

    [Fact]
    public async Task ApproveAndPayPayroll_ShouldValidateCostCenterAndCreatePaymentVoucher()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.SystemSettings.AddRange(
            new SystemSetting { Key = "PayrollExpenseAccountId", Value = "5201", Group = "HR" },
            new SystemSetting { Key = "PayrollPayableAccountId", Value = "2101", Group = "HR" }
        );
        ctx.Departments.Add(new Department { Id = 1, NameAr = "المالية", Code = "D1" });
        ctx.Positions.Add(new Position { Id = 1, TitleAr = "محاسب" });
        ctx.Employees.Add(new Employee
        {
            Id = 1, EmployeeNumber = "E1", FirstNameAr = "أحمد", LastNameAr = "علي", DepartmentId = 1, PositionId = 1, CostCenterId = 2
        });

        var payroll = new Payroll
        {
            Id = 1,
            PeriodName = "يناير 2026",
            FiscalPeriodId = 2,
            TotalNetSalary = 2500m,
            Status = PayrollStatus.Draft,
            Lines = new List<PayrollLine>
            {
                new() { Id = 1, EmployeeId = 1, BasicSalary = 2500m, NetSalary = 2500m }
            }
        };
        ctx.Payrolls.Add(payroll);
        await ctx.SaveChangesAsync();

        var approved = await new ApprovePayrollCommandHandler(ctx).Handle(new ApprovePayrollCommand { PayrollId = 1, Username = "admin" }, CancellationToken.None);
        approved.Should().BeTrue();

        var voucherId = await new PayPayrollCommandHandler(ctx).Handle(new PayPayrollCommand
        {
            PayrollId = 1,
            PaymentMethod = Domain.Accounting.Enums.PaymentMethod.Safe,
            SafeId = 1,
            PaymentDate = new DateTime(2026, 2, 10),
            Username = "admin",
            IsAdmin = true
        }, CancellationToken.None);

        var updatedPayroll = await ctx.Payrolls.FindAsync(1);
        updatedPayroll!.Status.Should().Be(PayrollStatus.Paid);

        var voucher = await ctx.Vouchers.Include(v => v.JournalEntry).ThenInclude(j => j!.Lines).FirstAsync(v => v.Id == voucherId);
        voucher.VoucherType.Should().Be(VoucherType.Payment);
        voucher.TotalAmount.Should().Be(2500m);
        voucher.JournalEntry!.Status.Should().Be(JournalEntryStatus.Posted);
        voucher.JournalEntry.Lines.Sum(l => l.BaseDebitAmount).Should().Be(2500m);
        voucher.JournalEntry.Lines.Sum(l => l.BaseCreditAmount).Should().Be(2500m);
    }

    [Fact]
    public async Task PostSalesInvoice_WithGlobalDiscountAndTax_ShouldProduceBalancedJournalEntry()
    {
        using var ctx = AccountingTestDbHelper.CreateContext();
        ctx.Accounts.AddRange(
            new Account { Id = 4102, AccountCode = "4102", AccountNameAr = "خصم مبيعات", ParentAccountId = 40, AccountType = AccountType.Revenue, AccountNature = AccountNature.Debit, Level = 2, IsActive = true },
            new Account { Id = 2103, AccountCode = "2103", AccountNameAr = "ضريبة المبيعات", ParentAccountId = 20, AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 2, IsActive = true }
        );
        ctx.Branches.Add(new Branch
        {
            Id = 1, Code = "B1", NameAr = "فرع 1", RevenueAccountId = 4101, CostOfGoodsAccountId = 5101,
            InventoryAccountId = 1105, TaxAccountId = 2103, DiscountAccountId = 4102,
            CustomerReceivableAccountId = 1104, CostCenterId = 2, IsActive = true
        });
        ctx.Warehouses.Add(new Warehouse { Id = 1, Code = "W1", NameAr = "مستودع", IsActive = true });
        ctx.Items.Add(new Item { Id = 1, ItemCode = "IT1", NameAr = "خدمة", TrackInventory = false, IsActive = true });
        ctx.SalesSettings.Add(new Domain.Sales.Entities.SalesSettings { Id = 1, DefaultTaxRate = 15m, AutoPostJournalEntries = true, SplitJournalEntries = false });
        await ctx.SaveChangesAsync();

        var invoiceId = await new CreateSalesInvoiceCommandHandler(ctx).Handle(new CreateSalesInvoiceCommand
        {
            CustomerId = 1, BranchId = 1, WarehouseId = 1,
            InvoiceType = SalesInvoiceType.CreditSale,
            InvoiceDate = new DateTime(2026, 2, 15),
            DiscountAmount = 200m,
            Lines = new List<SalesInvoiceLineInput>
            {
                new() { LineType = InvoiceLineType.Item, ItemId = 1, Quantity = 1m, UnitPrice = 1000m, TaxPercentage = 15m }
            }
        }, CancellationToken.None);

        await new PostSalesInvoiceCommandHandler(ctx).Handle(new PostSalesInvoiceCommand { InvoiceId = invoiceId, CostCenterId = 2 }, CancellationToken.None);

        var invoice = await ctx.SalesInvoices.Include(i => i.JournalEntry).ThenInclude(j => j!.Lines).FirstAsync(i => i.Id == invoiceId);
        // Net = 1000 - 200 = 800, Tax = 120, Total = 920. JE: Dr Cust 920 + Dr Disc 200 = 1120; Cr Rev 1000 + Cr Tax 120 = 1120!
        var je = invoice.JournalEntry!;
        je.Lines.Sum(l => l.BaseDebitAmount).Should().Be(1120m);
        je.Lines.Sum(l => l.BaseCreditAmount).Should().Be(1120m);
        je.Lines.Where(l => l.AccountId == 2103).Sum(l => l.BaseCreditAmount).Should().Be(120m);
    }
}
