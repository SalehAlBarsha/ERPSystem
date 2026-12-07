using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Application.POS.Queries;
using ERPSystem.Domain.POS.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ERPSystem.Tests.POS;

public class PosSessionAndAccountingTests
{
    [Fact]
    public async Task SessionLifecycle_SoftCloseHardCloseAndRevert_ShouldGenerateAndCleanBalancedJournalEntries()
    {
        using var ctx = PosTestDbHelper.CreateContext();

        // Seed a prior closed session + open credit sale for Customer 2 (so DebtCollection has an invoice to allocate against)
        var priorSession = new ERPSystem.Domain.POS.Entities.PosSession
        {
            SessionNumber = "SESS-PRIOR-001",
            PosConfigId = 1,
            OpenedByUserId = 1,
            OpenedAt = DateTime.UtcNow.AddDays(-1),
            ClosedAt = DateTime.UtcNow.AddDays(-1).AddHours(8),
            Status = PosSessionStatus.HardClosed
        };
        ctx.PosSessions.Add(priorSession);
        await ctx.SaveChangesAsync();

        ctx.PosOrders.Add(new ERPSystem.Domain.POS.Entities.PosOrder
        {
            OrderNumber = "ORD-PRIOR-001",
            SessionId = priorSession.Id,
            CustomerId = 2,
            OrderDate = DateTime.UtcNow.AddDays(-1),
            SubTotal = 50m,
            TotalAmount = 50m,
            PaidAmount = 0m,
            RemainingAmount = 50m,
            Status = PosOrderStatus.Completed,
            Type = PosOrderType.CreditSale
        });
        await ctx.SaveChangesAsync();

        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx, openingBalance: 100m, userId: 1);

        var orderHandler = new CreateOrderCommandHandler(ctx);
        var cashHandler = new RecordCashMovementCommandHandler(ctx);
        var debtHandler = new CollectDebtCommandHandler(ctx);

        // 1. Tax-inclusive / exclusive order with Cash + Visa + Clearing split
        // Subtotal 200, Tax 30, Total 230: 100 Cash + 80 Visa (1.5% fee = 1.2) + 50 Clearing (Customer 1 -> Vendor 1)
        await orderHandler.Handle(new CreateOrderCommand
        {
            SessionId = sessionId,
            CustomerId = 1,
            OrderDate = DateTime.UtcNow,
            SubTotal = 200m,
            DiscountAmount = 0m,
            TaxAmount = 30m,
            TotalAmount = 230m,
            PaidAmount = 230m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 10m, UnitOfMeasureId = 1, UnitPrice = 20m, UnitCost = 10m, TaxAmount = 30m, LineTotal = 200m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 100m, Type = PosPaymentType.Payment },
                new() { PaymentMethodId = 2, Amount = 80m, Reference = "TX-9988", Type = PosPaymentType.Payment },
                new() { PaymentMethodId = 4, Amount = 50m, Type = PosPaymentType.Payment }
            }
        }, CancellationToken.None);

        // 2. Petty cash out (20) + Cash debt collection (50) for Customer 2
        await cashHandler.Handle(new RecordCashMovementCommand
        {
            SessionId = sessionId,
            Type = PosCashMovementType.CashOut,
            Amount = 20m,
            Reason = "مصروف تشغيل",
            PerformedByUserId = 1
        }, CancellationToken.None);

        await debtHandler.Handle(new CollectDebtCommand
        {
            SessionId = sessionId,
            CustomerId = 2,
            PaymentMethodId = 1,
            Amount = 50m,
            PerformedByUserId = 1
        }, CancellationToken.None);

        // Expected Cash = 100 (open) + 100 (cash sale) + 50 (debt coll) - 20 (cash out) = 230. Report closing = 225 (-5 cash shortage)
        var softHandler = new SoftCloseSessionCommandHandler(ctx);
        await softHandler.Handle(new SoftCloseSessionCommand
        {
            SessionId = sessionId,
            ClosingBalance = 225m,
            DifferenceNotes = "عجز بسيط"
        }, CancellationToken.None);

        var sess = await ctx.PosSessions.FindAsync(sessionId);
        sess!.Status.Should().Be(PosSessionStatus.SoftClosed);
        sess.ExpectedBalance.Should().Be(230m);
        sess.Difference.Should().Be(-5m);

        // Reopen then SoftClose again
        var reopenHandler = new ReopenSessionCommandHandler(ctx);
        await reopenHandler.Handle(new ReopenSessionCommand { SessionId = sessionId }, CancellationToken.None);
        (await ctx.PosSessions.FindAsync(sessionId))!.Status.Should().Be(PosSessionStatus.Open);

        await softHandler.Handle(new SoftCloseSessionCommand { SessionId = sessionId, ClosingBalance = 225m }, CancellationToken.None);

        // Hard close & verify Journal Entries
        var hardHandler = new HardCloseSessionCommandHandler(ctx);
        var posted = await hardHandler.Handle(new HardCloseSessionCommand { SessionId = sessionId, ClosedByUserId = 2 }, CancellationToken.None);
        posted.Should().BeTrue();

        sess = await ctx.PosSessions.FindAsync(sessionId);
        sess!.Status.Should().Be(PosSessionStatus.HardClosed);
        sess.JournalEntryId.Should().NotBeNull();
        sess.CogsJournalEntryId.Should().NotBeNull();

        var salesJe = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == sess.JournalEntryId);
        salesJe.Lines.Sum(l => l.DebitAmount).Should().Be(salesJe.Lines.Sum(l => l.CreditAmount));

        // Verify Clearing Vendor debit line on VendorPayableAccountId (2101)
        salesJe.Lines.Should().Contain(l => l.AccountId == 2101 && l.VendorId == 1 && l.DebitAmount == 50m);
        // Verify Bank Fee line (80 * 1.5% = 1.2)
        salesJe.Lines.Should().Contain(l => l.AccountId == 5204 && l.DebitAmount == 1.2m);
        // Verify Tax Payable credit = 30
        salesJe.Lines.Should().Contain(l => l.AccountId == 2103 && l.CreditAmount == 30m);
        // Verify Revenue credit = 200
        salesJe.Lines.Should().Contain(l => l.AccountId == 4101 && l.CreditAmount == 200m);

        var cogsJe = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == sess.CogsJournalEntryId);
        cogsJe.Lines.Should().Contain(l => l.AccountId == 5101 && l.DebitAmount == 100m);
        cogsJe.Lines.Should().Contain(l => l.AccountId == 1105 && l.CreditAmount == 100m);

        // Revert Hard Close -> deletes JEs and moves session back to SoftClosed
        var revertHandler = new RevertHardCloseSessionCommandHandler(ctx);
        await revertHandler.Handle(new RevertHardCloseSessionCommand { SessionId = sessionId }, CancellationToken.None);

        sess = await ctx.PosSessions.FindAsync(sessionId);
        sess!.Status.Should().Be(PosSessionStatus.SoftClosed);
        sess.JournalEntryId.Should().BeNull();
        sess.CogsJournalEntryId.Should().BeNull();
        (await ctx.JournalEntries.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task HardClose_TaxInclusiveRevenueDeduction_ShouldNotDoubleCountTaxInRevenue()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var config = await ctx.PosConfigs.FindAsync(1);
        config!.TaxInclusive = true;
        config.TaxRate = 0.15m;
        await ctx.SaveChangesAsync();

        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx, 0m, 1);
        var orderHandler = new CreateOrderCommandHandler(ctx);

        // Inclusive item: LineTotal = 115 (100 revenue + 15 tax)
        await orderHandler.Handle(new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 115m,
            TotalAmount = 115m,
            PaidAmount = 115m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 115m, UnitCost = 10m, LineTotal = 115m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 115m, Type = PosPaymentType.Payment }
            }
        }, CancellationToken.None);

        await new SoftCloseSessionCommandHandler(ctx).Handle(new SoftCloseSessionCommand { SessionId = sessionId, ClosingBalance = 115m }, CancellationToken.None);
        await new HardCloseSessionCommandHandler(ctx).Handle(new HardCloseSessionCommand { SessionId = sessionId, ClosedByUserId = 2 }, CancellationToken.None);

        var sess = await ctx.PosSessions.FindAsync(sessionId);
        var salesJe = await ctx.JournalEntries.Include(j => j.Lines).FirstAsync(j => j.Id == sess!.JournalEntryId);

        salesJe.Lines.Sum(l => l.DebitAmount).Should().Be(salesJe.Lines.Sum(l => l.CreditAmount));
        salesJe.Lines.First(l => l.AccountId == 4101).CreditAmount.Should().Be(100m);
        salesJe.Lines.First(l => l.AccountId == 2103).CreditAmount.Should().Be(15m);
    }

    [Fact]
    public async Task SupervisorPinAndCancelOrder_ShouldEnforceRolesAuditLogsAndOrderStatuses()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var setPinHandler = new SetUserPosPinCommandHandler(ctx);
        var verifyHandler = new VerifySupervisorPinCommandHandler(ctx);
        var cancelHandler = new CancelPosOrderCommandHandler(ctx);

        // Supervisor user (Id 2) PIN = "2580", Cashier user (Id 1) PIN = "1111"
        var valid = await verifyHandler.Handle(new VerifySupervisorPinCommand
        {
            Pin = "2580",
            ActionName = "PosOrder.Discount",
            CurrentUserId = 1
        }, CancellationToken.None);
        valid.Approved.Should().BeTrue();
        valid.SupervisorUserId.Should().Be(2);
        (await ctx.AuditLogs.CountAsync(a => a.Action == "POS_SupervisorApproval:PosOrder.Discount")).Should().Be(1);

        // Cashier-only user PIN must fail even though it matches a user's PosPinHash
        var cashierPinAttempt = await verifyHandler.Handle(new VerifySupervisorPinCommand
        {
            Pin = "1111",
            ActionName = "PosOrder.Discount"
        }, CancellationToken.None);
        cashierPinAttempt.Approved.Should().BeFalse();

        // Update Supervisor PIN -> verify new PIN works
        await setPinHandler.Handle(new SetUserPosPinCommand { UserId = 2, Pin = "9944" }, CancellationToken.None);
        var updatedValid = await verifyHandler.Handle(new VerifySupervisorPinCommand { Pin = "9944", ActionName = "PosOrder.Edit" }, CancellationToken.None);
        updatedValid.Approved.Should().BeTrue();

        // Cancel Draft order succeeds; completed order throws
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx, 100m, 1);
        var draftOrder = new ERPSystem.Domain.POS.Entities.PosOrder
        {
            OrderNumber = "DRAFT-001",
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            Status = PosOrderStatus.Draft,
            Type = PosOrderType.Sale
        };
        ctx.PosOrders.Add(draftOrder);
        await ctx.SaveChangesAsync();

        var cancelled = await cancelHandler.Handle(new CancelPosOrderCommand { OrderId = draftOrder.Id, Reason = "اختبار" }, CancellationToken.None);
        cancelled.Should().BeTrue();
        (await ctx.PosOrders.FindAsync(draftOrder.Id))!.Status.Should().Be(PosOrderStatus.Cancelled);

        // Reject non-draft
        await Assert.ThrowsAsync<Exception>(() => cancelHandler.Handle(new CancelPosOrderCommand { OrderId = draftOrder.Id }, CancellationToken.None));
    }

    [Fact]
    public async Task QueriesAndValidators_ShouldReturnWarehouseCatalogSummaryMovementsAndValidateCreditOrders()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx, 50m, 1);

        // Catalog query with WarehouseId = 2 should show Item 1 qty = 50 and AdditionalBarcodes ["ALT-1001"]
        var catalogWh2 = await new GetPosProductsQueryHandler(ctx).Handle(new GetPosProductsQuery { PosConfigId = 1, WarehouseId = 2 }, CancellationToken.None);
        var item1 = catalogWh2.First(p => p.Id == 1);
        item1.AvailableQuantity.Should().Be(50m);
        item1.AdditionalBarcodes.Should().Contain("ALT-1001");

        // Catalog query with WarehouseId = 1 should include Item 3 with secondary UOM
        var catalogWh1 = await new GetPosProductsQueryHandler(ctx).Handle(new GetPosProductsQuery { PosConfigId = 1, WarehouseId = 1 }, CancellationToken.None);
        var item3 = catalogWh1.First(p => p.Id == 3);
        item3.SecondaryUOMId.Should().Be(2);
        item3.ConversionFactor.Should().Be(12m);

        // Cash movement query
        await new RecordCashMovementCommandHandler(ctx).Handle(new RecordCashMovementCommand
        {
            SessionId = sessionId,
            Type = PosCashMovementType.CashIn,
            Amount = 25m,
            Reason = "دعم عهدة",
            PerformedByUserId = 1
        }, CancellationToken.None);
        var movements = await new GetSessionCashMovementsQueryHandler(ctx).Handle(new GetSessionCashMovementsQuery { SessionId = sessionId }, CancellationToken.None);
        movements.Should().HaveCount(1);
        movements[0].Amount.Should().Be(25m);

        // Summary query
        var summary = await new GetSessionSummaryQueryHandler(ctx).Handle(new GetSessionSummaryQuery { SessionId = sessionId }, CancellationToken.None);
        summary.ExpectedBalance.Should().Be(75m);

        // Validator: CreditSale with empty Payments succeeds; Sale with PaidAmount > 0 & empty Payments fails
        var validator = new CreateOrderCommandValidator();
        var creditResult = validator.Validate(new CreateOrderCommand
        {
            SessionId = sessionId,
            Type = PosOrderType.CreditSale,
            TotalAmount = 50m,
            PaidAmount = 0m,
            Lines = new List<CreatePosOrderLineRequest> { new() { ItemId = 1, Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 50m, LineTotal = 50m } }
        });
        creditResult.IsValid.Should().BeTrue();

        var unpaidCashResult = validator.Validate(new CreateOrderCommand
        {
            SessionId = sessionId,
            Type = PosOrderType.Sale,
            TotalAmount = 50m,
            PaidAmount = 50m,
            Lines = new List<CreatePosOrderLineRequest> { new() { ItemId = 1, Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 50m, LineTotal = 50m } }
        });
        unpaidCashResult.IsValid.Should().BeFalse();
    }
}
