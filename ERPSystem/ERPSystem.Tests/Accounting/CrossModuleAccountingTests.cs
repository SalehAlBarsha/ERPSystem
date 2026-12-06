using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.HR.Payroll.Commands;
using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.Sales.Commands;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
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
}
