using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.Inventory.Movements.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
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
}
