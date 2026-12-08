using ERPSystem.Application.Sales.Commands;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.Sales.Enums;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Infrastructure.Data;
using ERPSystem.Tests.POS;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.Sales;

public class SalesInvoiceTests
{
    private static ERPDbContext CreateSalesContext(InvoiceCorrectionMethod correctionMethod = InvoiceCorrectionMethod.CancelAndRecreate)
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

        ctx.SalesSettings.Add(new SalesSettings
        {
            Id = 1,
            SalesInvoicePrefix = "SINV-",
            DefaultTaxRate = 15m,
            AutoPostJournalEntries = true,
            SplitJournalEntries = true,
            CorrectionMethod = correctionMethod
        });

        ctx.SaveChanges();
        return ctx;
    }

    [Fact]
    public async Task CreateAndPostSalesInvoice_ServiceFreeTextLine_ShouldNotThrowAndShouldCreateBalancedJournal()
    {
        using var ctx = CreateSalesContext();

        var createHandler = new CreateSalesInvoiceCommandHandler(ctx);
        var invoiceId = await createHandler.Handle(new CreateSalesInvoiceCommand
        {
            CustomerId = 2,
            BranchId = 1,
            WarehouseId = 1,
            InvoiceType = SalesInvoiceType.CreditSale,
            InvoiceDate = new DateTime(2026, 2, 10),
            Lines = new List<SalesInvoiceLineInput>
            {
                new()
                {
                    LineType = InvoiceLineType.FreeText,
                    FreeTextDescription = "خدمة تركيب وصيانة",
                    Quantity = 2m,
                    UnitPrice = 100m
                }
            }
        }, default);

        var postHandler = new PostSalesInvoiceCommandHandler(ctx);
        var posted = await postHandler.Handle(new PostSalesInvoiceCommand { InvoiceId = invoiceId }, default);

        posted.Should().BeTrue();
        var invoice = await ctx.SalesInvoices
            .Include(i => i.JournalEntry!).ThenInclude(j => j.Lines)
            .FirstAsync(i => i.Id == invoiceId);

        invoice.Status.Should().Be(SalesInvoiceStatus.Approved);
        invoice.JournalEntry.Should().NotBeNull();
        invoice.JournalEntry!.Lines.Sum(l => l.BaseDebitAmount).Should()
            .Be(invoice.JournalEntry.Lines.Sum(l => l.BaseCreditAmount));
    }

    [Fact]
    public async Task CreateAndPostSalesInvoice_InventoryItem_ShouldDeductStockAndGenerateBalancedEntries()
    {
        using var ctx = CreateSalesContext();

        var createHandler = new CreateSalesInvoiceCommandHandler(ctx);
        var invoiceId = await createHandler.Handle(new CreateSalesInvoiceCommand
        {
            CustomerId = 2,
            BranchId = 1,
            WarehouseId = 1,
            InvoiceType = SalesInvoiceType.CreditSale,
            InvoiceDate = new DateTime(2026, 2, 11),
            Lines = new List<SalesInvoiceLineInput>
            {
                new()
                {
                    LineType = InvoiceLineType.Item,
                    ItemId = 1,
                    Quantity = 5m,
                    UnitPrice = 20m
                }
            }
        }, default);

        var postHandler = new PostSalesInvoiceCommandHandler(ctx);
        var posted = await postHandler.Handle(new PostSalesInvoiceCommand { InvoiceId = invoiceId }, default);

        posted.Should().BeTrue();
        var balance = await ctx.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 1 && b.WarehouseId == 1);
        balance.Quantity.Should().Be(95m);

        var journalEntries = await ctx.JournalEntries.Include(j => j.Lines).ToListAsync();
        journalEntries.Should().HaveCountGreaterThanOrEqualTo(2); // Recognition + COGS
        foreach (var je in journalEntries)
        {
            je.Lines.Sum(l => l.BaseDebitAmount).Should().Be(je.Lines.Sum(l => l.BaseCreditAmount));
        }
    }

    [Fact]
    public async Task CancelSalesInvoice_RepeatedWithCancelAndRecreate_ShouldGenerateUniqueRevNumbers()
    {
        using var ctx = CreateSalesContext(InvoiceCorrectionMethod.CancelAndRecreate);
        var createHandler = new CreateSalesInvoiceCommandHandler(ctx);
        var postHandler = new PostSalesInvoiceCommandHandler(ctx);
        var cancelHandler = new CancelSalesInvoiceCommandHandler(ctx);

        var invoiceId = await createHandler.Handle(new CreateSalesInvoiceCommand
        {
            CustomerId = 2,
            BranchId = 1,
            WarehouseId = 1,
            InvoiceType = SalesInvoiceType.CreditSale,
            InvoiceDate = new DateTime(2026, 2, 12),
            Lines = new List<SalesInvoiceLineInput>
            {
                new() { LineType = InvoiceLineType.FreeText, FreeTextDescription = "بند خدمة", Quantity = 1m, UnitPrice = 50m }
            }
        }, default);

        await postHandler.Handle(new PostSalesInvoiceCommand { InvoiceId = invoiceId }, default);
        var original = await ctx.SalesInvoices.FindAsync(invoiceId);

        // Pre-seed a conflicting -REV invoice number to simulate repeated cancel-and-recreate collision
        ctx.SalesInvoices.Add(new SalesInvoice
        {
            InvoiceNumber = $"{original!.InvoiceNumber}-REV",
            InvoiceDate = new DateTime(2026, 2, 12),
            InvoiceType = SalesInvoiceType.CreditSale,
            Status = SalesInvoiceStatus.Cancelled,
            CustomerId = 1,
            BranchId = 1,
            WarehouseId = 1
        });
        await ctx.SaveChangesAsync();

        await cancelHandler.Handle(new CancelSalesInvoiceCommand { InvoiceId = invoiceId }, default);

        var secondRev = await ctx.SalesInvoices.FirstAsync(i => i.ModifiedFromInvoiceId == invoiceId);
        secondRev.InvoiceNumber.Should().Be($"{original.InvoiceNumber}-REV-2");
    }
}
