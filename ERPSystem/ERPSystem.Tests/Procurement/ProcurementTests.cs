using ERPSystem.Application.Procurement.PurchaseInvoices;
using ERPSystem.Application.Procurement.PurchaseRequests.Commands;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Infrastructure.Data;
using ERPSystem.Tests.POS;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Procurement;

public class ProcurementTests
{
    private static ERPDbContext CreateProcurementContext()
    {
        var ctx = PosTestDbHelper.CreateContext();

        ctx.Branches.Add(new Branch
        {
            Id = 1,
            Code = "BR-01",
            NameAr = "الفرع الرئيسي",
            IsActive = true,
            DefaultWarehouseId = 1,
            RevenueAccountId = 4101,
            CostOfGoodsAccountId = 5101,
            InventoryAccountId = 1105,
            TaxAccountId = 2103,
            CustomerReceivableAccountId = 1104
        });

        ctx.SystemSettings.Add(
            new SystemSetting { Key = "PurchaseTaxAccountId", Value = "2103", Group = "Accounting" }
        );

        ctx.SaveChanges();
        return ctx;
    }

    [Fact]
    public async Task CreatePurchaseRequest_ShouldPersistDraftWithLines()
    {
        using var ctx = CreateProcurementContext();
        var handler = new CreatePurchaseRequestCommandHandler(ctx);

        var id = await handler.Handle(new CreatePurchaseRequestCommand
        {
            RequestDate = new DateTime(2026, 2, 10),
            ExpectedDate = new DateTime(2026, 2, 17),
            Notes = "طلب شراء اختباري",
            Lines = new List<CreatePurchaseRequestLineCommand>
            {
                new() { ItemId = 1, Quantity = 10m, UnitOfMeasureId = 1, Description = "تزويد مخزون" }
            }
        }, default);

        var pr = await ctx.PurchaseRequests.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == id);
        pr.Should().NotBeNull();
        pr!.Status.Should().Be(PurchaseRequestStatus.Draft);
        pr.Lines.Should().HaveCount(1);
        pr.Lines.First().Quantity.Should().Be(10m);
    }

    [Fact]
    public async Task CreateAndPostPurchaseInvoice_ShouldUpdateWarehouseStockWacAndVendorBalance()
    {
        using var ctx = CreateProcurementContext();
        var handler = new CreatePurchaseInvoiceCommandHandler(ctx);

        var invoiceId = await handler.Handle(new CreatePurchaseInvoiceCommand
        {
            InvoiceType = PurchaseInvoiceType.Credit,
            InvoiceDate = new DateTime(2026, 2, 15),
            VendorId = 1,
            BranchId = 1,
            WarehouseId = 1,
            PostImmediately = true,
            Lines = new List<PurchaseInvoiceLineInput>
            {
                new()
                {
                    ItemId = 1,
                    Quantity = 20m,
                    UnitPrice = 15m,
                    TaxPercentage = 0m
                }
            }
        }, default);

        var invoice = await ctx.PurchaseInvoices
            .Include(i => i.JournalEntry!).ThenInclude(j => j.Lines)
            .FirstAsync(i => i.Id == invoiceId);

        invoice.Status.Should().Be(PurchaseInvoiceStatus.Posted);
        invoice.JournalEntry.Should().NotBeNull();
        invoice.JournalEntry!.Lines.Sum(l => l.BaseDebitAmount).Should()
            .Be(invoice.JournalEntry.Lines.Sum(l => l.BaseCreditAmount));

        // Initial stock was 100 @ 10 = 1000. Added 20 @ 15 = 300 => 120 units @ 1300/120 = 10.8333
        var bal = await ctx.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 1 && b.WarehouseId == 1);
        bal.Quantity.Should().Be(120m);
        bal.AverageCost.Should().BeApproximately(10.8333m, 0.001m);

        var vendor = await ctx.Vendors.FindAsync(1);
        vendor!.Balance.Should().Be(300m);
    }
}
