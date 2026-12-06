using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.Inventory.Movements.DTOs;
using ERPSystem.Application.Inventory.Movements.Queries;
using ERPSystem.Application.Inventory.Reports.Queries;
using ERPSystem.Application.Inventory.Warehouses.Queries;
using ERPSystem.Infrastructure.Data;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.System.Entities;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace ERPSystem.Tests;

public class InventoryMovementTests
{
    [Fact]
    public async Task GoodsReceipt_Approve_ShouldUpdateBalancesAndWAC()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item
        {
            Id = 1,
            ItemCode = "ITEM-WAC",
            NameAr = "صنف التكلفة المرجحة",
            NameEn = "WAC Item",
            PrimaryUOMId = 1,
            CurrentCost = 0
        };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);

        // 1st Goods Receipt: Qty 10 @ UnitCost 100 = Total 1000
        var movId1 = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsReceipt,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 1, Quantity = 10, UnitCost = 100 }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId1, PostJournalEntry = false }, CancellationToken.None);

        // Assert 1: WAC should be 100
        var itemAfter1 = await context.Items.FindAsync(1);
        itemAfter1!.CurrentCost.Should().Be(100);

        var balance1 = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 1 && b.WarehouseId == 1);
        balance1!.Quantity.Should().Be(10);
        balance1.TotalValue.Should().Be(1000);

        // 2nd Goods Receipt: Qty 10 @ UnitCost 200 = Total 2000
        // New Total Qty = 20, Total Value = 3000 -> Expected WAC = 150
        var movId2 = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsReceipt,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 1, Quantity = 10, UnitCost = 200 }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId2, PostJournalEntry = false }, CancellationToken.None);

        // Assert 2: WAC should be updated to 150
        var itemAfter2 = await context.Items.FindAsync(1);
        itemAfter2!.CurrentCost.Should().Be(150);

        var balance2 = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 1 && b.WarehouseId == 1);
        balance2!.Quantity.Should().Be(20);
        balance2.TotalValue.Should().Be(3000);
    }

    [Fact]
    public async Task GoodsIssue_ShouldThrow_WhenStockIsInsufficient()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        context.Items.Add(new Item { Id = 2, ItemCode = "ITEM-INSUFF", NameAr = "صنف رصيد متبقي", PrimaryUOMId = 1 });
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var command = new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsIssue,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 2, Quantity = 5, UnitCost = 10 }
            }
        };

        // Act & Assert
        var act = async () => await createHandler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*الرصيد المتاح غير كافٍ*");
    }

    [Fact]
    public async Task GoodsIssue_ShouldPreventIssue_FromFrozenBatch()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 3, ItemCode = "ITEM-BATCH", NameAr = "صنف دفعة", PrimaryUOMId = 1, IsBatchTracked = true };
        var batch = new ItemBatch { Id = 10, ItemId = 3, BatchNumber = "B-FROZEN", IsFrozen = true, IsActive = true };
        var balance = new ItemWarehouseBalance { ItemId = 3, WarehouseId = 1, Quantity = 50, AverageCost = 10, TotalValue = 500 };
        var batchBalance = new ItemBatchBalance { ItemBatchId = 10, WarehouseId = 1, Quantity = 50 };

        context.Items.Add(item);
        context.ItemBatches.Add(batch);
        context.ItemWarehouseBalances.Add(balance);
        context.ItemBatchBalances.Add(batchBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var command = new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsIssue,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 3, Quantity = 5, BatchNumber = "B-FROZEN" }
            }
        };

        // Act & Assert
        var act = async () => await createHandler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*مجمدة ولا يمكن السحب منها*");
    }

    [Fact]
    public async Task SerialTracking_ReceiptAndIssueFlow_ShouldUpdateSerialStatus()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 4, ItemCode = "ITEM-SERIAL", NameAr = "صنف سيريال", PrimaryUOMId = 1, IsSerialTracked = true };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);

        // 1. Goods Receipt with serial "SN-1001"
        var receiptId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsReceipt,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput
                {
                    ItemId = 4,
                    Quantity = 1,
                    UnitCost = 500,
                    SerialNumbers = new List<string> { "SN-1001" }
                }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = receiptId, PostJournalEntry = false }, CancellationToken.None);

        // Assert 1: Serial status should be Available and assigned to Warehouse 1
        var serial1 = await context.ItemSerials.FirstOrDefaultAsync(s => s.SerialNumber == "SN-1001");
        serial1.Should().NotBeNull();
        serial1!.Status.Should().Be(ItemSerialStatus.Available);
        serial1.WarehouseId.Should().Be(1);

        // 2. Goods Issue with serial "SN-1001"
        var issueId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsIssue,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput
                {
                    ItemId = 4,
                    Quantity = 1,
                    UnitCost = 500,
                    SerialNumbers = new List<string> { "SN-1001" }
                }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = issueId, PostJournalEntry = false }, CancellationToken.None);

        // Assert 2: Serial status should be Issued and WarehouseId set to null
        var serial2 = await context.ItemSerials.FirstOrDefaultAsync(s => s.SerialNumber == "SN-1001");
        serial2!.Status.Should().Be(ItemSerialStatus.Issued);
        serial2.WarehouseId.Should().BeNull();
    }

    [Fact]
    public async Task StockTransfer_Accept_ShouldTransferBalancesBetweenWarehouses()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 5, ItemCode = "ITEM-TRANSFER", NameAr = "صنف تحويل", PrimaryUOMId = 1 };
        var sourceBalance = new ItemWarehouseBalance { ItemId = 5, WarehouseId = 1, Quantity = 100, AverageCost = 50, TotalValue = 5000 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(sourceBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var acceptHandler = new AcceptTransferCommandHandler(context);

        // 1. Create StockTransfer from WH 1 to WH 2
        var transferId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockTransfer,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            DestinationWarehouseId = 2,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 5, Quantity = 40, UnitCost = 50 }
            }
        }, CancellationToken.None);

        // Status should be Pending
        var movPending = await context.InventoryMovements.FindAsync(transferId);
        movPending!.Status.Should().Be(MovementStatus.Pending);

        // 2. Accept Transfer
        var acceptResult = await acceptHandler.Handle(new AcceptTransferCommand { Id = transferId, PostJournalEntry = false }, CancellationToken.None);

        // Assert
        acceptResult.Should().BeTrue();
        var movApproved = await context.InventoryMovements.FindAsync(transferId);
        movApproved!.Status.Should().Be(MovementStatus.Approved);

        var srcBal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 5 && b.WarehouseId == 1);
        var destBal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 5 && b.WarehouseId == 2);

        srcBal!.Quantity.Should().Be(60);
        destBal!.Quantity.Should().Be(40);
        destBal.AverageCost.Should().Be(50);
    }

    [Fact]
    public async Task RecallMovement_ShouldReverseBalancesAndResetToDraft()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 6, ItemCode = "ITEM-RECALL", NameAr = "صنف استرجاع", PrimaryUOMId = 1 };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);
        var recallHandler = new RecallInventoryMovementCommandHandler(context);

        var movId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsReceipt,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 6, Quantity = 20, UnitCost = 100 }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId, PostJournalEntry = true }, CancellationToken.None);

        var balBefore = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 6 && b.WarehouseId == 1);
        balBefore!.Quantity.Should().Be(20);

        var movBefore = await context.InventoryMovements.FindAsync(movId);
        movBefore!.Status.Should().Be(MovementStatus.Posted);
        movBefore.JournalEntryId.Should().NotBeNull();
        var jeId = movBefore.JournalEntryId!.Value;

        // Act: Recall movement
        var recallResult = await recallHandler.Handle(new RecallInventoryMovementCommand { Id = movId }, CancellationToken.None);

        // Assert
        recallResult.Should().BeTrue();
        var movAfter = await context.InventoryMovements.FindAsync(movId);
        movAfter!.Status.Should().Be(MovementStatus.Draft);
        movAfter.JournalEntryId.Should().BeNull();

        var balAfter = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 6 && b.WarehouseId == 1);
        balAfter!.Quantity.Should().Be(0);

        var jeAfter = await context.JournalEntries.FindAsync(jeId);
        jeAfter.Should().BeNull();
    }

    [Fact]
    public async Task RejectTransfer_ShouldSetRejectedStatusWithoutAffectingBalances()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 7, ItemCode = "ITEM-REJECT", NameAr = "صنف رفض التحويل", PrimaryUOMId = 1 };
        var sourceBalance = new ItemWarehouseBalance { ItemId = 7, WarehouseId = 1, Quantity = 50, AverageCost = 30, TotalValue = 1500 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(sourceBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var rejectHandler = new RejectTransferCommandHandler(context);

        var transferId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockTransfer,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            DestinationWarehouseId = 2,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 7, Quantity = 20, UnitCost = 30 }
            }
        }, CancellationToken.None);

        // Act: Reject
        var result = await rejectHandler.Handle(new RejectTransferCommand
        {
            Id = transferId,
            RejectionReason = "البضاعة تالفة"
        }, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var mov = await context.InventoryMovements.FindAsync(transferId);
        mov!.Status.Should().Be(MovementStatus.Rejected);
        mov.RejectionReason.Should().Be("البضاعة تالفة");

        var srcBal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 7 && b.WarehouseId == 1);
        srcBal!.Quantity.Should().Be(50);

        var destBal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 7 && b.WarehouseId == 2);
        destBal.Should().BeNull();
    }

    [Fact]
    public async Task OpeningBalance_ShouldInitializeWarehouseStock()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 8, ItemCode = "ITEM-OB", NameAr = "صنف رصيد افتتاحي", PrimaryUOMId = 1 };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);

        var movId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.OpeningBalance,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 8, Quantity = 100, UnitCost = 25 }
            }
        }, CancellationToken.None);

        // Act
        var result = await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId, PostJournalEntry = true }, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var mov = await context.InventoryMovements.FindAsync(movId);
        mov!.Status.Should().Be(MovementStatus.Posted);

        var balance = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 8 && b.WarehouseId == 1);
        balance.Should().NotBeNull();
        balance!.Quantity.Should().Be(100);
        balance.AverageCost.Should().Be(25);
        balance.TotalValue.Should().Be(2500);

        var itemDb = await context.Items.FindAsync(8);
        itemDb!.CurrentCost.Should().Be(25);
    }

    [Fact]
    public async Task ShortageAndOverageAdjustments_ShouldUpdateStockCorrectly()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 9, ItemCode = "ITEM-ADJ", NameAr = "صنف تسوية", PrimaryUOMId = 1 };
        var initBalance = new ItemWarehouseBalance { ItemId = 9, WarehouseId = 1, Quantity = 50, AverageCost = 10, TotalValue = 500 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(initBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);

        // 1. Shortage Adjustment (-10)
        var shortageId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.ShortageAdjustment,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 9, Quantity = 10 }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = shortageId }, CancellationToken.None);

        var balAfterShortage = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 9 && b.WarehouseId == 1);
        balAfterShortage!.Quantity.Should().Be(40);

        // 2. Overage Adjustment (+5)
        var overageId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.OverageAdjustment,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 9, Quantity = 5, UnitCost = 10 }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = overageId }, CancellationToken.None);

        var balAfterOverage = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 9 && b.WarehouseId == 1);
        balAfterOverage!.Quantity.Should().Be(45);
    }

    [Fact]
    public async Task StockTransfer_ShouldReserveStock_AndReleaseOnAccept()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 101, ItemCode = "ITEM-RES-TEST", NameAr = "صنف حجز تحويل", PrimaryUOMId = 1 };
        var sourceBalance = new ItemWarehouseBalance { ItemId = 101, WarehouseId = 1, Quantity = 100, ReservedQuantity = 0, AverageCost = 20, TotalValue = 2000 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(sourceBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var acceptHandler = new AcceptTransferCommandHandler(context);

        // 1. Create StockTransfer of 30 units
        var transferId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockTransfer,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            DestinationWarehouseId = 2,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 101, Quantity = 30, UnitCost = 20 }
            }
        }, CancellationToken.None);

        // Assert reservation
        var balAfterCreate = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 101 && b.WarehouseId == 1);
        balAfterCreate!.Quantity.Should().Be(100);
        balAfterCreate.ReservedQuantity.Should().Be(30);

        // 2. Accept Transfer
        var acceptResult = await acceptHandler.Handle(new AcceptTransferCommand { Id = transferId, PostJournalEntry = false }, CancellationToken.None);
        acceptResult.Should().BeTrue();

        // Assert deduction and reservation release
        var srcBal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 101 && b.WarehouseId == 1);
        var destBal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 101 && b.WarehouseId == 2);

        srcBal!.Quantity.Should().Be(70);
        srcBal.ReservedQuantity.Should().Be(0);
        destBal!.Quantity.Should().Be(30);
    }

    [Fact]
    public async Task StockTransfer_Cancel_ShouldReleaseReservation()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 102, ItemCode = "ITEM-CANCEL-RES", NameAr = "صنف إلغاء حجز", PrimaryUOMId = 1 };
        var sourceBalance = new ItemWarehouseBalance { ItemId = 102, WarehouseId = 1, Quantity = 80, ReservedQuantity = 0, AverageCost = 15, TotalValue = 1200 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(sourceBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var cancelHandler = new CancelInventoryMovementCommandHandler(context);

        // Create transfer of 25 units
        var transferId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockTransfer,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            DestinationWarehouseId = 2,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 102, Quantity = 25, UnitCost = 15 }
            }
        }, CancellationToken.None);

        var balPending = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 102 && b.WarehouseId == 1);
        balPending!.ReservedQuantity.Should().Be(25);

        // Act: Cancel the pending transfer
        var cancelResult = await cancelHandler.Handle(new CancelInventoryMovementCommand { Id = transferId }, CancellationToken.None);
        cancelResult.Should().BeTrue();

        // Assert reservation released
        var balCancelled = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 102 && b.WarehouseId == 1);
        balCancelled!.Quantity.Should().Be(80);
        balCancelled.ReservedQuantity.Should().Be(0);
    }

    [Fact]
    public async Task StockTransfer_ConcurrentIssue_ExceedingAvailable_ShouldThrow()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 103, ItemCode = "ITEM-AVAIL-TEST", NameAr = "صنف متاح", PrimaryUOMId = 1 };
        // Total = 50
        var sourceBalance = new ItemWarehouseBalance { ItemId = 103, WarehouseId = 1, Quantity = 50, ReservedQuantity = 0, AverageCost = 10, TotalValue = 500 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(sourceBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);

        // 1. Transfer 40 units (Pending -> 40 reserved, 10 remaining available)
        await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockTransfer,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            DestinationWarehouseId = 2,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 103, Quantity = 40, UnitCost = 10 }
            }
        }, CancellationToken.None);

        // 2. Attempt GoodsIssue of 20 units (Available is only 10)
        var issueCommand = new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsIssue,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 103, Quantity = 20 }
            }
        };

        // Act & Assert
        var act = async () => await createHandler.Handle(issueCommand, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*الرصيد المتاح غير كافٍ*");
    }

    [Fact]
    public async Task SalesReturn_PostJournalEntry_ShouldCreditCOGS()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 104, ItemCode = "ITEM-SR-JE", NameAr = "صنف مرتجع مبيعات قيد", PrimaryUOMId = 1, CurrentCost = 50 };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);

        var movId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.SalesReturn,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            CustomerId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 104, Quantity = 4, UnitCost = 50 }
            }
        }, CancellationToken.None);

        // Act: Approve with PostJournalEntry = true
        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId, PostJournalEntry = true }, CancellationToken.None);

        // Assert: Journal entry lines should debit Inventory (101) and credit COGS (103)
        var mov = await context.InventoryMovements.FindAsync(movId);
        mov!.JournalEntryId.Should().NotBeNull();

        var je = await context.JournalEntries.Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == mov.JournalEntryId);
        je.Should().NotBeNull();
        je!.Lines.Should().HaveCount(2);

        var debitLine = je.Lines.FirstOrDefault(l => l.DebitAmount > 0);
        var creditLine = je.Lines.FirstOrDefault(l => l.CreditAmount > 0);

        debitLine.Should().NotBeNull();
        debitLine!.AccountId.Should().Be(101); // Inventory Account
        debitLine.DebitAmount.Should().Be(200);

        creditLine.Should().NotBeNull();
        creditLine!.AccountId.Should().Be(103); // COGS Account (Reversing COGS expense)
        creditLine.CreditAmount.Should().Be(200);
    }

    [Fact]
    public async Task AllowNegativeInventory_WhenEnabled_ShouldAllowIssueWithNegativeBalance()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 105, ItemCode = "ITEM-NEG-TEST", NameAr = "صنف سالب", PrimaryUOMId = 1, CurrentCost = 25 };
        context.Items.Add(item);

        // Enable negative inventory in settings
        var negSetting = await context.SystemSettings.FirstOrDefaultAsync(s => s.Group == "Inventory" && s.Key == "AllowNegativeInventory");
        if (negSetting == null)
        {
            context.SystemSettings.Add(new SystemSetting { Group = "Inventory", Key = "AllowNegativeInventory", Value = "true" });
        }
        else
        {
            negSetting.Value = "true";
        }
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);

        // Act: Issue 10 units when initial stock is 0
        var movId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsIssue,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 105, Quantity = 10, UnitCost = 25 }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId, PostJournalEntry = false }, CancellationToken.None);

        // Assert: warehouse balance should be negative (-10)
        var bal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 105 && b.WarehouseId == 1);
        bal.Should().NotBeNull();
        bal!.Quantity.Should().Be(-10);
    }

    [Fact]
    public async Task Movement_SecondaryUOM_ShouldConvertQuantityAndCostToPrimary()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item
        {
            Id = 106,
            ItemCode = "ITEM-UOM-CONV",
            NameAr = "صنف وحدات مركبة",
            PrimaryUOMId = 1,
            SecondaryUOMId = 2,
            ConversionFactor = 12 // 1 Box = 12 Pieces
        };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);

        // Act: Enter 5 Boxes at 120 per Box (10 per Piece)
        var movId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsReceipt,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput
                {
                    ItemId = 106,
                    Quantity = 5,
                    UnitCost = 120,
                    UnitOfMeasureId = 2 // Secondary UOM
                }
            }
        }, CancellationToken.None);

        // Assert: MovementLine in database has been normalized to primary UOM (60 pieces @ 10 each)
        var mov = await context.InventoryMovements.Include(m => m.Lines).FirstOrDefaultAsync(m => m.Id == movId);
        mov.Should().NotBeNull();
        mov!.Lines.Should().HaveCount(1);
        var line = mov.Lines.First();
        line.Quantity.Should().Be(60);
        line.UnitCost.Should().Be(10);
        line.TotalCost.Should().Be(600);
    }

    [Fact]
    public async Task GetWarehousesQuery_WithUserId_ShouldFilterToAssignedWarehouses()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        // User assigned only to Warehouse 2
        context.UserWarehouses.Add(new UserWarehouse { UserId = "user-clerk-1", WarehouseId = 2 });
        await context.SaveChangesAsync();

        var handler = new GetWarehousesQueryHandler(context);

        // Act 1: Query with assigned user
        var userWarehouses = await handler.Handle(new GetWarehousesQuery { UserId = "user-clerk-1" }, CancellationToken.None);
        userWarehouses.Should().HaveCount(1);
        userWarehouses.First().Id.Should().Be(2);

        // Act 2: Query for user without restrictions / admin (null UserId)
        var allWarehouses = await handler.Handle(new GetWarehousesQuery { UserId = null }, CancellationToken.None);
        allWarehouses.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetInventoryValuationReportQuery_ShouldSucceedAndReturnValuation()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var cat = new ItemCategory { Id = 1, Code = "CAT-01", NameAr = "فئة عامة", NameEn = "General" };
        var uom = new UnitOfMeasure { Id = 1, Code = "PCS", NameAr = "حبة", NameEn = "Piece" };
        context.ItemCategories.Add(cat);
        context.UnitsOfMeasure.Add(uom);

        var item = new Item
        {
            Id = 201,
            ItemCode = "VAL-01",
            NameAr = "صنف تقييم",
            NameEn = "Valuation Item",
            PrimaryUOMId = 1,
            PrimaryUOM = uom,
            CategoryId = 1,
            Category = cat,
            CurrentCost = 50,
            CostingMethod = CostingMethod.WeightedAverage
        };
        context.Items.Add(item);
        var wh = await context.Warehouses.FindAsync(1);
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            Id = 501,
            ItemId = 201,
            Item = item,
            WarehouseId = 1,
            Warehouse = wh!,
            Quantity = 20,
            AverageCost = 50,
            TotalValue = 1000
        });
        await context.SaveChangesAsync();

        var handler = new GetInventoryValuationReportQueryHandler(context);

        // Act
        var result = await handler.Handle(new GetInventoryValuationReportQuery(), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        var reportItem = result.FirstOrDefault(r => r.ItemId == 201);
        reportItem.Should().NotBeNull();
        reportItem!.TotalValuation.Should().Be(1000);
        reportItem.CostingMethod.Should().Be("WeightedAverage");
    }

    [Fact]
    public async Task GetPendingTransfersQuery_ShouldReturnPendingTransfersWithCorrectTotals()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 202, ItemCode = "TR-01", NameAr = "صنف تحويل", NameEn = "Transfer Item", PrimaryUOMId = 1 };
        context.Items.Add(item);

        var mov = new InventoryMovement
        {
            Id = 301,
            MovementNumber = "TRF-PENDING-001",
            MovementType = MovementType.StockTransfer,
            Status = MovementStatus.Pending,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            DestinationWarehouseId = 2,
            CreatedAt = DateTime.UtcNow,
            Lines = new List<InventoryMovementLine>
            {
                new InventoryMovementLine { ItemId = 202, Quantity = 5, UnitCost = 10, TotalCost = 50 }
            }
        };
        context.InventoryMovements.Add(mov);
        await context.SaveChangesAsync();

        var handler = new GetPendingTransfersQueryHandler(context);

        // Act
        var result = await handler.Handle(new GetPendingTransfersQuery(), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        var transfer = result.FirstOrDefault(t => t.Id == 301);
        transfer.Should().NotBeNull();
        transfer!.TotalQuantity.Should().Be(5);
        transfer.TotalCost.Should().Be(50);
    }

    [Fact]
    public async Task GetInventoryMovementsQuery_WithEmptyMovementLines_ShouldHandleNullSumsWithoutException()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var movEmpty = new InventoryMovement
        {
            Id = 302,
            MovementNumber = "DRAFT-EMPTY-001",
            MovementType = MovementType.StockAddition,
            Status = MovementStatus.Draft,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            CreatedAt = DateTime.UtcNow,
            Lines = new List<InventoryMovementLine>()
        };
        context.InventoryMovements.Add(movEmpty);
        await context.SaveChangesAsync();

        var handler = new GetInventoryMovementsQueryHandler(context);

        // Act
        var result = await handler.Handle(new GetInventoryMovementsQuery { MovementType = MovementType.StockAddition }, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        var found = result.FirstOrDefault(m => m.Id == 302);
        found.Should().NotBeNull();
        found!.TotalQuantity.Should().Be(0);
        found.TotalCost.Should().Be(0);
    }

    [Fact]
    public async Task ShortageAndOverageAdjustment_CreateAndUpdate_ShouldWorkCorrectly()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item
        {
            Id = 401,
            ItemCode = "ITEM-ADJ-TEST",
            NameAr = "صنف اختبار التسوية",
            NameEn = "Adjustment Test Item",
            PrimaryUOMId = 1,
            CurrentCost = 50
        };
        context.Items.Add(item);

        // Warehouse balance of 20 units @ 50
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            ItemId = 401,
            WarehouseId = 1,
            Quantity = 20,
            AverageCost = 50,
            TotalValue = 1000
        });
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var updateHandler = new UpdateInventoryMovementCommandHandler(context);
        var queryHandler = new GetInventoryMovementsQueryHandler(context);

        // 1. Create ShortageAdjustment with custom unit cost 60 and IssueReason.Damage
        var shortageId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.ShortageAdjustment,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            IssueReason = IssueReason.Damage,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 401, Quantity = 2, UnitCost = 60 }
            }
        }, CancellationToken.None);

        var shortage = await context.InventoryMovements.Include(m => m.Lines).FirstOrDefaultAsync(m => m.Id == shortageId);
        shortage.Should().NotBeNull();
        shortage!.MovementType.Should().Be(MovementType.ShortageAdjustment);
        shortage.IssueReason.Should().Be(IssueReason.Damage);
        shortage.Lines.First().UnitCost.Should().Be(60);
        shortage.Lines.First().TotalCost.Should().Be(120);

        // 2. Create OverageAdjustment with AdditionReason.Surplus
        var overageId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.OverageAdjustment,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            AdditionReason = AdditionReason.Surplus,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 401, Quantity = 5, UnitCost = 55 }
            }
        }, CancellationToken.None);

        var overage = await context.InventoryMovements.Include(m => m.Lines).FirstOrDefaultAsync(m => m.Id == overageId);
        overage.Should().NotBeNull();
        overage!.MovementType.Should().Be(MovementType.OverageAdjustment);
        overage.AdditionReason.Should().Be(AdditionReason.Surplus);
        overage.Lines.First().UnitCost.Should().Be(55);

        // 3. Query both using MovementTypes
        var adjustments = await queryHandler.Handle(new GetInventoryMovementsQuery
        {
            MovementTypes = new List<MovementType> { MovementType.ShortageAdjustment, MovementType.OverageAdjustment }
        }, CancellationToken.None);

        adjustments.Should().Contain(m => m.Id == shortageId);
        adjustments.Should().Contain(m => m.Id == overageId);

        // 4. Update shortage movement
        var updateSuccess = await updateHandler.Handle(new UpdateInventoryMovementCommand
        {
            Id = shortageId,
            MovementType = MovementType.ShortageAdjustment,
            IssueReason = IssueReason.Expiry,
            MovementDate = DateTime.Today,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 401, Quantity = 3, UnitCost = 65 }
            }
        }, CancellationToken.None);

        updateSuccess.Should().BeTrue();
        var updatedShortage = await context.InventoryMovements.Include(m => m.Lines).FirstOrDefaultAsync(m => m.Id == shortageId);
        updatedShortage!.IssueReason.Should().Be(IssueReason.Expiry);
        updatedShortage.Lines.First().Quantity.Should().Be(3);
        updatedShortage.Lines.First().UnitCost.Should().Be(65);
    }

    [Fact]
    public async Task GetItemsPagedQuery_WithSearchAndWarehouseId_ShouldWorkCorrectly()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        context.UnitsOfMeasure.Add(new UnitOfMeasure { Id = 1, Code = "PCS", NameAr = "قطعة" });
        var item = new Item
        {
            Id = 501,
            ItemCode = "A001",
            NameAr = "صنف أ",
            NameEn = "Item A",
            PrimaryUOMId = 1,
            CurrentCost = 100,
            IsActive = true
        };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            ItemId = 501,
            WarehouseId = 2,
            Quantity = 10,
            AverageCost = 100,
            TotalValue = 1000
        });
        await context.SaveChangesAsync();

        var handler = new ERPSystem.Application.Inventory.Items.Queries.GetItemsPagedQueryHandler(context);
        var result = await handler.Handle(new ERPSystem.Application.Inventory.Items.Queries.GetItemsPagedQuery
        {
            Search = "A",
            WarehouseId = 2,
            PageSize = 20,
            PageNumber = 0
        }, CancellationToken.None);

        result.Should().NotBeNull();
        result.Items.Should().NotBeEmpty();
        result.Items.First().ItemCode.Should().Be("A001");
        result.Items.First().WarehouseBalances.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreateCombinedAdjustment_ShouldCreateSingleStockAdjustmentMovement_AndCompoundJournalEntry()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();

        var item1 = new Item { Id = 601, ItemCode = "SHORT-1", NameAr = "صنف عجز", PrimaryUOMId = 1, CurrentCost = 50 };
        var item2 = new Item { Id = 602, ItemCode = "OVER-1", NameAr = "صنف زيادة", PrimaryUOMId = 1, CurrentCost = 100 };
        context.Items.AddRange(item1, item2);

        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            ItemId = 601,
            WarehouseId = 1,
            Quantity = 20,
            AverageCost = 50,
            TotalValue = 1000
        });

        await context.SaveChangesAsync();

        var mockMediator = new Mock<IMediator>();
        var createMovHandler = new CreateInventoryMovementCommandHandler(context);
        var approveMovHandler = new ApproveInventoryMovementCommandHandler(context);

        mockMediator.Setup(m => m.Send(It.IsAny<CreateInventoryMovementCommand>(), It.IsAny<CancellationToken>()))
            .Returns<CreateInventoryMovementCommand, CancellationToken>((cmd, ct) => createMovHandler.Handle(cmd, ct));

        mockMediator.Setup(m => m.Send(It.IsAny<ApproveInventoryMovementCommand>(), It.IsAny<CancellationToken>()))
            .Returns<ApproveInventoryMovementCommand, CancellationToken>((cmd, ct) => approveMovHandler.Handle(cmd, ct));

        var combinedHandler = new CreateCombinedAdjustmentCommandHandler(context, mockMediator.Object);

        var command = new CreateCombinedAdjustmentCommand
        {
            WarehouseId = 1,
            MovementDate = new DateTime(2026, 2, 1),
            PostImmediately = true,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 601, Quantity = 5, UnitCost = 50, IsShortage = true },
                new InventoryMovementLineInput { ItemId = 602, Quantity = 3, UnitCost = 100, IsShortage = false }
            }
        };

        // Act
        var result = await combinedHandler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.MovementId.Should().BeGreaterThan(0);

        // Crucial assertion: exactly ONE movement created in database!
        var movements = await context.InventoryMovements
            .Include(m => m.Lines)
            .Include(m => m.JournalEntry)
                .ThenInclude(je => je!.Lines)
            .ToListAsync();

        movements.Should().HaveCount(1);

        var mov = movements.Single();
        mov.Id.Should().Be(result.MovementId);
        mov.MovementType.Should().Be(MovementType.StockAdjustment);
        mov.MovementNumber.Should().StartWith("ADJ-");
        mov.Lines.Should().HaveCount(2);

        // Shortage line
        var shortageLine = mov.Lines.Single(l => l.ItemId == 601);
        shortageLine.IsShortage.Should().BeTrue();
        shortageLine.Quantity.Should().Be(5);

        // Overage line
        var overageLine = mov.Lines.Single(l => l.ItemId == 602);
        overageLine.IsShortage.Should().BeFalse();
        overageLine.Quantity.Should().Be(3);

        // Stock balances updated properly
        var bal1 = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 601 && b.WarehouseId == 1);
        bal1!.Quantity.Should().Be(15); // 20 - 5 = 15

        var bal2 = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 602 && b.WarehouseId == 1);
        bal2!.Quantity.Should().Be(3); // 0 + 3 = 3

        // Compound Journal Entry assertions
        mov.JournalEntryId.Should().NotBeNull();
        mov.JournalEntry.Should().NotBeNull();
        var je = mov.JournalEntry!;
        je.Lines.Should().NotBeEmpty();

        var totalDebit = je.Lines.Sum(l => l.DebitAmount);
        var totalCredit = je.Lines.Sum(l => l.CreditAmount);
        totalDebit.Should().Be(totalCredit);
        totalDebit.Should().Be(550); // Shortage 5*50 = 250, Overage 3*100 = 300 => 250 + 300 = 550
    }

    [Fact]
    public async Task Cancel_And_Recall_StockAdjustment_ShouldReverseShortageAndOverageBalances()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        var item1 = new Item { Id = 701, ItemCode = "ADJ-S", NameAr = "صنف عجز", PrimaryUOMId = 1, CurrentCost = 50 };
        var item2 = new Item { Id = 702, ItemCode = "ADJ-O", NameAr = "صنف فائض", PrimaryUOMId = 1, CurrentCost = 100 };
        context.Items.AddRange(item1, item2);
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            ItemId = 701,
            WarehouseId = 1,
            Quantity = 20,
            AverageCost = 50,
            TotalValue = 1000
        });
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);
        var cancelHandler = new CancelInventoryMovementCommandHandler(context);
        var recallHandler = new RecallInventoryMovementCommandHandler(context);

        var movId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockAdjustment,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 701, Quantity = 5, UnitCost = 50, IsShortage = true },
                new InventoryMovementLineInput { ItemId = 702, Quantity = 3, UnitCost = 100, IsShortage = false }
            }
        }, CancellationToken.None);

        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId, PostJournalEntry = true }, CancellationToken.None);

        (await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 701 && b.WarehouseId == 1)).Quantity.Should().Be(15);
        (await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 702 && b.WarehouseId == 1)).Quantity.Should().Be(3);

        // Recall back to Draft
        await recallHandler.Handle(new RecallInventoryMovementCommand { Id = movId }, CancellationToken.None);
        (await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 701 && b.WarehouseId == 1)).Quantity.Should().Be(20);
        (await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 702 && b.WarehouseId == 1)).Quantity.Should().Be(0);

        // Re-approve then Cancel
        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = movId, PostJournalEntry = true }, CancellationToken.None);
        await cancelHandler.Handle(new CancelInventoryMovementCommand { Id = movId }, CancellationToken.None);

        (await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 701 && b.WarehouseId == 1)).Quantity.Should().Be(20);
        (await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 702 && b.WarehouseId == 1)).Quantity.Should().Be(0);
        (await context.InventoryMovements.FindAsync(movId))!.Status.Should().Be(MovementStatus.Cancelled);
    }

    [Fact]
    public async Task DeleteDraftIncomingMovement_WithSerials_ShouldRemoveOrphanedSerials()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 703, ItemCode = "SN-DEL", NameAr = "صنف سيريال حذف", PrimaryUOMId = 1, IsSerialTracked = true };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var deleteHandler = new DeleteInventoryMovementCommandHandler(context);

        var movId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsReceipt,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 703, Quantity = 1, UnitCost = 100, SerialNumbers = new List<string> { "SN-ORPHAN-1" } }
            }
        }, CancellationToken.None);

        (await context.ItemSerials.CountAsync(s => s.SerialNumber == "SN-ORPHAN-1")).Should().Be(1);

        await deleteHandler.Handle(new DeleteInventoryMovementCommand { Id = movId }, CancellationToken.None);

        (await context.ItemSerials.CountAsync(s => s.SerialNumber == "SN-ORPHAN-1")).Should().Be(0);

        // Re-creating a receipt with the same serial should succeed cleanly
        var movId2 = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.GoodsReceipt,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 703, Quantity = 1, UnitCost = 100, SerialNumbers = new List<string> { "SN-ORPHAN-1" } }
            }
        }, CancellationToken.None);
        movId2.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Recall_ApprovedStockTransfer_ShouldResetToPendingAndReReserveStock()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 704, ItemCode = "TRF-RECALL", NameAr = "صنف تحويل مسترجع", PrimaryUOMId = 1, CurrentCost = 20 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance { ItemId = 704, WarehouseId = 1, Quantity = 50, AverageCost = 20, TotalValue = 1000 });
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var acceptHandler = new AcceptTransferCommandHandler(context);
        var recallHandler = new RecallInventoryMovementCommandHandler(context);

        var trfId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockTransfer,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            DestinationWarehouseId = 2,
            Lines = new List<InventoryMovementLineInput> { new InventoryMovementLineInput { ItemId = 704, Quantity = 15 } }
        }, CancellationToken.None);

        await acceptHandler.Handle(new AcceptTransferCommand { Id = trfId, PostJournalEntry = true }, CancellationToken.None);
        (await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 704 && b.WarehouseId == 2)).Quantity.Should().Be(15);

        // Recall accepted transfer
        await recallHandler.Handle(new RecallInventoryMovementCommand { Id = trfId }, CancellationToken.None);

        var trf = await context.InventoryMovements.FindAsync(trfId);
        trf!.Status.Should().Be(MovementStatus.Pending);
        trf.JournalEntryId.Should().BeNull();

        var src = await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 704 && b.WarehouseId == 1);
        src.Quantity.Should().Be(50);
        src.ReservedQuantity.Should().Be(15);

        var dst = await context.ItemWarehouseBalances.FirstAsync(b => b.ItemId == 704 && b.WarehouseId == 2);
        dst.Quantity.Should().Be(0);
    }

    [Fact]
    public async Task GetItemMovementReport_WithStockAdjustment_ShouldComputeInOutAndRunningBalance()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        context.UnitsOfMeasure.Add(new UnitOfMeasure { Id = 1, Code = "PCS", NameAr = "قطعة", NameEn = "Piece" });
        context.Items.Add(new Item { Id = 705, ItemCode = "RPT-705", NameAr = "صنف تقرير", PrimaryUOMId = 1, CurrentCost = 10 });
        await context.SaveChangesAsync();

        var createHandler = new CreateInventoryMovementCommandHandler(context);
        var approveHandler = new ApproveInventoryMovementCommandHandler(context);

        var obId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.OpeningBalance,
            MovementDate = DateTime.Today.AddDays(-2),
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput> { new InventoryMovementLineInput { ItemId = 705, Quantity = 10, UnitCost = 10 } }
        }, CancellationToken.None);
        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = obId, PostJournalEntry = false }, CancellationToken.None);

        var adjId = await createHandler.Handle(new CreateInventoryMovementCommand
        {
            MovementType = MovementType.StockAdjustment,
            MovementDate = DateTime.Today,
            WarehouseId = 1,
            Lines = new List<InventoryMovementLineInput>
            {
                new InventoryMovementLineInput { ItemId = 705, Quantity = 4, UnitCost = 10, IsShortage = false },
                new InventoryMovementLineInput { ItemId = 705, Quantity = 3, UnitCost = 10, IsShortage = true }
            }
        }, CancellationToken.None);
        await approveHandler.Handle(new ApproveInventoryMovementCommand { Id = adjId, PostJournalEntry = false }, CancellationToken.None);

        var rptHandler = new ERPSystem.Application.Inventory.Reports.Queries.GetItemMovementReportQueryHandler(context);
        var rows = await rptHandler.Handle(new ERPSystem.Application.Inventory.Reports.Queries.GetItemMovementReportQuery
        {
            ItemId = 705,
            WarehouseId = 1,
            FromDate = DateTime.Today.AddDays(-5),
            ToDate = DateTime.Today
        }, CancellationToken.None);

        rows.Should().HaveCount(3);
        rows[0].InQuantity.Should().Be(10);
        rows[0].RunningBalance.Should().Be(10);
        rows[1].InQuantity.Should().Be(4);
        rows[1].RunningBalance.Should().Be(14);
        rows[2].OutQuantity.Should().Be(3);
        rows[2].RunningBalance.Should().Be(11);
    }
}

