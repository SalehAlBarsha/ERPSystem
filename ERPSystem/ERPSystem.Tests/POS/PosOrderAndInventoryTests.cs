using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.POS.Enums;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ERPSystem.Tests.POS;

public class PosOrderAndInventoryTests
{
    [Fact]
    public async Task CreateOrder_StandardCashSale_ShouldDeductStockAndPreventLocalIdDuplicates()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx);
        var handler = new CreateOrderCommandHandler(ctx);

        var cmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            LocalId = "local-cash-1",
            OrderDate = DateTime.UtcNow,
            SubTotal = 40m,
            TaxAmount = 6m,
            TotalAmount = 46m,
            PaidAmount = 50m,
            ChangeAmount = 4m,
            RemainingAmount = 0m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 2m, UnitOfMeasureId = 1, UnitPrice = 20m, UnitCost = 10m, LineTotal = 40m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 46m, Type = PosPaymentType.Payment }
            }
        };

        var order1 = await handler.Handle(cmd, CancellationToken.None);
        var order2 = await handler.Handle(cmd, CancellationToken.None); // idempotency check

        order1.Id.Should().BeGreaterThan(0);
        order2.Id.Should().Be(order1.Id);

        var balance = await ctx.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 1 && b.WarehouseId == 1);
        balance.Quantity.Should().Be(98m);

        var movCount = await ctx.InventoryMovements.CountAsync();
        movCount.Should().Be(1);
    }

    [Fact]
    public async Task CreateOrder_ServiceItemWithoutInventoryTracking_ShouldSucceedWithoutMovement()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx);
        var handler = new CreateOrderCommandHandler(ctx);

        var cmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 30m,
            TaxAmount = 4.5m,
            TotalAmount = 34.5m,
            PaidAmount = 34.5m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 2, ItemNameAr = "خدمة صيانة", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 30m, UnitCost = 0m, LineTotal = 30m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 34.5m, Type = PosPaymentType.Payment }
            }
        };

        var order = await handler.Handle(cmd, CancellationToken.None);

        order.Id.Should().BeGreaterThan(0);
        (await ctx.InventoryMovements.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CreateOrder_SecondaryUomSale_ShouldDeductConvertedPrimaryQuantityAndSetPrimaryCogs()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx);
        var handler = new CreateOrderCommandHandler(ctx);

        // Item 3: 1 Box = 12 PCS, CurrentCost = 5 per PCS, stock = 120 PCS
        var cmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 240m,
            TaxAmount = 0m,
            TotalAmount = 240m,
            PaidAmount = 240m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 3, ItemNameAr = "مياه معبأة", Quantity = 2m, UnitOfMeasureId = 2, UnitPrice = 120m, LineTotal = 240m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 240m, Type = PosPaymentType.Payment }
            }
        };

        var order = await handler.Handle(cmd, CancellationToken.None);

        var balance = await ctx.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 3 && b.WarehouseId == 1);
        balance.Quantity.Should().Be(96m); // 120 - (2 * 12)

        var orderLine = await ctx.PosOrderLines.FirstAsync(l => l.OrderId == order.Id);
        // UnitCost on PosOrderLine stores total primary-equivalent cost per ordered unit (12 * 5 = 60) -> Quantity * UnitCost = 2 * 60 = 120
        (orderLine.Quantity * orderLine.UnitCost).Should().Be(120m);
    }

    [Fact]
    public async Task CreateOrder_MultiWarehouseAndBatchFefoSplitAndSerialTracking_ShouldWorkAccurately()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx);
        var handler = new CreateOrderCommandHandler(ctx);

        // 1. Warehouse 2 sale for Item 1 (50 in WH-2)
        var whCmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            WarehouseId = 2,
            OrderDate = DateTime.UtcNow,
            SubTotal = 100m,
            TotalAmount = 100m,
            PaidAmount = 100m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 5m, UnitOfMeasureId = 1, UnitPrice = 20m, LineTotal = 100m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 100m, Type = PosPaymentType.Payment }
            }
        };
        var whOrder = await handler.Handle(whCmd, CancellationToken.None);
        whOrder.WarehouseId.Should().Be(2);
        (await ctx.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 1 && b.WarehouseId == 2)).Quantity.Should().Be(45m);
        (await ctx.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 1 && b.WarehouseId == 1)).Quantity.Should().Be(100m);

        // 2. FEFO Batch splitting for Item 4 (Batch1=5 expiring +10d, Batch2=10 expiring +60d) -> order 8 units
        var batchCmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 120m,
            TotalAmount = 120m,
            PaidAmount = 120m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 4, ItemNameAr = "دواء صلاحية", Quantity = 8m, UnitOfMeasureId = 1, UnitPrice = 15m, LineTotal = 120m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 120m, Type = PosPaymentType.Payment }
            }
        };
        await handler.Handle(batchCmd, CancellationToken.None);
        (await ctx.ItemBatchBalances.FirstAsync(bb => bb.ItemBatchId == 1)).Quantity.Should().Be(0m);
        (await ctx.ItemBatchBalances.FirstAsync(bb => bb.ItemBatchId == 2)).Quantity.Should().Be(7m);

        // 3. Explicit cashier serial tracking (choose SN-002)
        var serialCmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 100m,
            TotalAmount = 100m,
            PaidAmount = 100m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new()
                {
                    ItemId = 5,
                    ItemNameAr = "جهاز سيريال",
                    Quantity = 1m,
                    UnitOfMeasureId = 1,
                    UnitPrice = 100m,
                    LineTotal = 100m,
                    SerialNumbers = new List<string> { "SN-002" }
                }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 100m, Type = PosPaymentType.Payment }
            }
        };
        var serialOrder = await handler.Handle(serialCmd, CancellationToken.None);
        var sn2 = await ctx.ItemSerials.FirstAsync(s => s.SerialNumber == "SN-002");
        sn2.Status.Should().Be(ItemSerialStatus.Issued);
        sn2.LastPosOrderId.Should().Be(serialOrder.Id);

        // Trying to sell already sold SN-002 should throw
        var badSerialCmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 100m,
            TotalAmount = 100m,
            PaidAmount = 100m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 5, ItemNameAr = "جهاز سيريال", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 100m, LineTotal = 100m, SerialNumbers = new List<string> { "SN-002" } }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 100m, Type = PosPaymentType.Payment }
            }
        };
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(badSerialCmd, CancellationToken.None));
    }

    [Fact]
    public async Task CreateOrder_TaxInclusiveAndEnableTaxDisabled_ShouldExtractOrZeroTaxProperly()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var config = await ctx.PosConfigs.FindAsync(1);
        config!.TaxInclusive = true;
        config.TaxRate = 0.15m;
        await ctx.SaveChangesAsync();

        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx);
        var handler = new CreateOrderCommandHandler(ctx);

        // Tax-inclusive total = 115 -> extracted tax should be 15, distributed on line
        var inclusiveCmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 115m,
            TaxAmount = 0m, // even if caller sends 0 on inclusive pricing, server extracts it
            TotalAmount = 115m,
            PaidAmount = 115m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 115m, LineTotal = 115m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 115m, Type = PosPaymentType.Payment }
            }
        };

        var order1 = await handler.Handle(inclusiveCmd, CancellationToken.None);
        order1.TaxAmount.Should().BeApproximately(15m, 0.01m);
        order1.Lines.Sum(l => l.TaxAmount).Should().Be(order1.TaxAmount);

        // Now disable tax on terminal
        config.EnableTax = false;
        await ctx.SaveChangesAsync();

        var noTaxCmd = new CreateOrderCommand
        {
            SessionId = sessionId,
            OrderDate = DateTime.UtcNow,
            SubTotal = 100m,
            TaxAmount = 15m,
            TotalAmount = 100m,
            PaidAmount = 100m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 5m, UnitOfMeasureId = 1, UnitPrice = 20m, LineTotal = 100m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 1, Amount = 100m, Type = PosPaymentType.Payment }
            }
        };

        var order2 = await handler.Handle(noTaxCmd, CancellationToken.None);
        order2.TaxAmount.Should().Be(0m);
        order2.Lines.Sum(l => l.TaxAmount).Should().Be(0m);
    }

    [Fact]
    public async Task CreateOrder_LiveCreditLimitAndClearingValidation_ShouldEnforceBusinessRules()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx);
        var handler = new CreateOrderCommandHandler(ctx);

        // Customer 1 has CreditLimit = 100. Order 1 on credit = 70 -> succeeds
        await handler.Handle(new CreateOrderCommand
        {
            SessionId = sessionId,
            CustomerId = 1,
            OrderDate = DateTime.UtcNow,
            SubTotal = 70m,
            TotalAmount = 70m,
            PaidAmount = 0m,
            RemainingAmount = 70m,
            Type = PosOrderType.CreditSale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 3.5m, UnitOfMeasureId = 1, UnitPrice = 20m, LineTotal = 70m }
            }
        }, CancellationToken.None);

        // Order 2 on credit = 50 -> total unposted debt 120 > 100 -> must throw
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateOrderCommand
        {
            SessionId = sessionId,
            CustomerId = 1,
            OrderDate = DateTime.UtcNow,
            SubTotal = 50m,
            TotalAmount = 50m,
            PaidAmount = 0m,
            RemainingAmount = 50m,
            Type = PosOrderType.CreditSale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 2.5m, UnitOfMeasureId = 1, UnitPrice = 20m, LineTotal = 50m }
            }
        }, CancellationToken.None));

        // Clearing payment on Customer 2 (no LinkedVendorId) -> must throw
        await Assert.ThrowsAsync<Exception>(() => handler.Handle(new CreateOrderCommand
        {
            SessionId = sessionId,
            CustomerId = 2,
            OrderDate = DateTime.UtcNow,
            SubTotal = 20m,
            TotalAmount = 20m,
            PaidAmount = 20m,
            Type = PosOrderType.Sale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 20m, LineTotal = 20m }
            },
            Payments = new List<CreatePosPaymentRequest>
            {
                new() { PaymentMethodId = 4, Amount = 20m, Type = PosPaymentType.Payment }
            }
        }, CancellationToken.None));
    }

    [Fact]
    public async Task CreateRefundOrder_AndProcessPayment_ShouldProrateDiscountReduceCreditDebtAndRestoreSerials()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var sessionId = PosTestDbHelper.OpenDefaultSession(ctx);
        var createHandler = new CreateOrderCommandHandler(ctx);
        var refundHandler = new CreateRefundOrderCommandHandler(ctx);
        var payHandler = new ProcessPaymentCommandHandler(ctx);

        // Credit Sale: 2 items @ 50 subtotal = 100, discount = 20, total = 80 on credit for Customer 2 (serial tracked SN-001)
        var origOrder = await createHandler.Handle(new CreateOrderCommand
        {
            SessionId = sessionId,
            CustomerId = 2,
            OrderDate = DateTime.UtcNow,
            SubTotal = 100m,
            DiscountAmount = 20m,
            TotalAmount = 80m,
            PaidAmount = 0m,
            RemainingAmount = 80m,
            Type = PosOrderType.CreditSale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 5, ItemNameAr = "جهاز سيريال", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 100m, LineTotal = 100m, Notes = "SN-001", SerialNumbers = new List<string> { "SN-001" } }
            }
        }, CancellationToken.None);

        // Refund 100% of invoice via Credit offset (0 cash paid)
        var refundDto = await refundHandler.Handle(new CreateRefundOrderCommand
        {
            SessionId = sessionId,
            OriginalOrderId = origOrder.Id,
            OrderDate = DateTime.UtcNow,
            SubTotal = 100m,
            DiscountAmount = 0m, // let handler prorate the 20m original discount!
            TotalAmount = 0m,
            PaidAmount = 0m,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 5, ItemNameAr = "جهاز سيريال", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 100m, LineTotal = 100m, Notes = "SN-001", SerialNumbers = new List<string> { "SN-001" } }
            }
        }, CancellationToken.None);

        refundDto.DiscountAmount.Should().Be(20m);
        refundDto.TotalAmount.Should().Be(80m);

        var origEntity = await ctx.PosOrders.FindAsync(origOrder.Id);
        origEntity!.RemainingAmount.Should().Be(0m);
        origEntity.Status.Should().Be(PosOrderStatus.Refunded);

        var sn1 = await ctx.ItemSerials.FirstAsync(s => s.SerialNumber == "SN-001");
        sn1.Status.Should().Be(ItemSerialStatus.Available);

        // Also test ProcessPaymentCommand reducing customer RemainingAmount
        var creditSale = await createHandler.Handle(new CreateOrderCommand
        {
            SessionId = sessionId,
            CustomerId = 2,
            OrderDate = DateTime.UtcNow,
            SubTotal = 60m,
            TotalAmount = 60m,
            PaidAmount = 0m,
            RemainingAmount = 60m,
            Type = PosOrderType.CreditSale,
            Lines = new List<CreatePosOrderLineRequest>
            {
                new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 3m, UnitOfMeasureId = 1, UnitPrice = 20m, LineTotal = 60m }
            }
        }, CancellationToken.None);

        var settled = await payHandler.Handle(new ProcessPaymentCommand
        {
            OrderId = creditSale.Id,
            SessionId = sessionId,
            PaymentMethodId = 1,
            Amount = 60m,
            Type = PosPaymentType.DebtCollection
        }, CancellationToken.None);

        settled.Should().BeTrue();
        var settledEntity = await ctx.PosOrders.FindAsync(creditSale.Id);
        settledEntity!.RemainingAmount.Should().Be(0m);
        settledEntity.PaidAmount.Should().Be(60m);
    }

    [Fact]
    public async Task SyncOfflineOrders_ReassignToOpenSession_ShouldMoveOrdersToActiveSession()
    {
        using var ctx = PosTestDbHelper.CreateContext();
        var oldSessionId = PosTestDbHelper.OpenDefaultSession(ctx, 100m, 1);

        // Soft close old session, then open a new session
        var softHandler = new SoftCloseSessionCommandHandler(ctx);
        await softHandler.Handle(new SoftCloseSessionCommand { SessionId = oldSessionId, ClosingBalance = 100m }, CancellationToken.None);
        var newSessionId = PosTestDbHelper.OpenDefaultSession(ctx, 200m, 1);

        var createHandler = new CreateOrderCommandHandler(ctx);
        var mediatorMock = new Mock<IMediator>();
        mediatorMock.Setup(m => m.Send(It.IsAny<CreateOrderCommand>(), It.IsAny<CancellationToken>()))
            .Returns((CreateOrderCommand cmd, CancellationToken ct) => createHandler.Handle(cmd, ct));

        var syncHandler = new SyncOfflineOrdersCommandHandler(mediatorMock.Object, ctx);
        var results = await syncHandler.Handle(new SyncOfflineOrdersCommand
        {
            SessionId = oldSessionId,
            ReassignToOpenSession = true,
            Orders = new List<CreatePosOrderRequest>
            {
                new()
                {
                    LocalId = "offline-reassign-1",
                    OrderDate = DateTime.UtcNow,
                    SubTotal = 20m,
                    TotalAmount = 20m,
                    PaidAmount = 20m,
                    Type = PosOrderType.Sale,
                    Lines = new List<CreatePosOrderLineRequest>
                    {
                        new() { ItemId = 1, ItemNameAr = "صنف قياسي", Quantity = 1m, UnitOfMeasureId = 1, UnitPrice = 20m, LineTotal = 20m }
                    },
                    Payments = new List<CreatePosPaymentRequest>
                    {
                        new() { PaymentMethodId = 1, Amount = 20m, Type = PosPaymentType.Payment }
                    }
                }
            }
        }, CancellationToken.None);

        results.Should().HaveCount(1);
        results[0].Success.Should().BeTrue();
        var order = await ctx.PosOrders.FindAsync(results[0].Id);
        order!.SessionId.Should().Be(newSessionId);
    }
}
