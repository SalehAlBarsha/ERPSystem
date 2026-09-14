using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Application.Inventory.PhysicalCounts.Commands;
using ERPSystem.Application.Inventory.PhysicalCounts.DTOs;
using ERPSystem.Application.Inventory.PhysicalCounts.Queries;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ERPSystem.Tests;

public class PhysicalCountTests
{
    [Fact]
    public async Task CreatePhysicalCount_ShouldAutoLoadWarehouseBalances()
    {
        // Arrange
        var context = TestDbContextFactory.CreateDbContext();
        context.Items.Add(new Item
        {
            Id = 1,
            ItemCode = "ITEM-01",
            NameAr = "صنف 1",
            NameEn = "Item 1",
            PrimaryUOMId = 1,
            TrackInventory = true,
            IsActive = true
        });
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            WarehouseId = 1,
            ItemId = 1,
            Quantity = 100,
            AverageCost = 50,
            TotalValue = 5000
        });
        await context.SaveChangesAsync();

        var handler = new CreatePhysicalCountCommandHandler(context);

        var command = new CreatePhysicalCountCommand
        {
            WarehouseId = 1,
            Description = "جرد دوري لعام 2026"
        };

        // Act
        var countId = await handler.Handle(command, CancellationToken.None);

        // Assert
        countId.Should().BeGreaterThan(0);
        var count = await context.PhysicalCounts.Include(c => c.Lines).FirstOrDefaultAsync(c => c.Id == countId);
        count.Should().NotBeNull();
        count!.WarehouseId.Should().Be(1);
        count.Status.Should().Be(PhysicalCountStatus.Draft);
        count.Lines.Should().NotBeEmpty();
    }

    [Fact]
    public async Task UpdatePhysicalCount_ShouldUpdateCountedQuantities()
    {
        // Arrange
        var context = TestDbContextFactory.CreateDbContext();
        context.Items.Add(new Item
        {
            Id = 1,
            ItemCode = "ITEM-01",
            NameAr = "صنف 1",
            NameEn = "Item 1",
            PrimaryUOMId = 1,
            TrackInventory = true,
            IsActive = true
        });
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            WarehouseId = 1,
            ItemId = 1,
            Quantity = 100,
            AverageCost = 50,
            TotalValue = 5000
        });
        await context.SaveChangesAsync();

        var createHandler = new CreatePhysicalCountCommandHandler(context);
        var countId = await createHandler.Handle(new CreatePhysicalCountCommand { WarehouseId = 1 }, CancellationToken.None);

        var updateHandler = new UpdatePhysicalCountCommandHandler(context);

        var updateCommand = new UpdatePhysicalCountCommand
        {
            Id = countId,
            Notes = "تم الفحص الفعلي",
            Lines = new List<PhysicalCountLineInput>
            {
                new PhysicalCountLineInput { ItemId = 1, CountedQuantity = 95, Notes = "عجز 5 قطع" }
            }
        };

        // Act
        var result = await updateHandler.Handle(updateCommand, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var queryHandler = new GetPhysicalCountByIdQueryHandler(context);
        var countDto = await queryHandler.Handle(new GetPhysicalCountByIdQuery { Id = countId }, CancellationToken.None);

        countDto.Should().NotBeNull();
        countDto!.Status.Should().Be(PhysicalCountStatus.InProgress);
        countDto.Lines.Should().ContainSingle(l => l.ItemId == 1 && l.CountedQuantity == 95 && l.DifferenceQuantity == -5);
    }

    [Fact]
    public async Task ApprovePhysicalCount_WithVariance_ShouldCreateAdjustmentMovementAndApprove()
    {
        // Arrange
        var context = TestDbContextFactory.CreateDbContext();
        context.Items.Add(new Item
        {
            Id = 1,
            ItemCode = "ITEM-01",
            NameAr = "صنف 1",
            NameEn = "Item 1",
            PrimaryUOMId = 1,
            TrackInventory = true,
            IsActive = true
        });
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            WarehouseId = 1,
            ItemId = 1,
            Quantity = 100,
            AverageCost = 50,
            TotalValue = 5000
        });
        await context.SaveChangesAsync();

        var createHandler = new CreatePhysicalCountCommandHandler(context);
        var countId = await createHandler.Handle(new CreatePhysicalCountCommand { WarehouseId = 1 }, CancellationToken.None);

        var updateHandler = new UpdatePhysicalCountCommandHandler(context);
        await updateHandler.Handle(new UpdatePhysicalCountCommand
        {
            Id = countId,
            Lines = new List<PhysicalCountLineInput>
            {
                new PhysicalCountLineInput { ItemId = 1, CountedQuantity = 90 }
            }
        }, CancellationToken.None);

        var mockMediator = new Mock<IMediator>();
        var createMovHandler = new CreateInventoryMovementCommandHandler(context);
        var approveMovHandler = new ApproveInventoryMovementCommandHandler(context);

        mockMediator.Setup(m => m.Send(It.IsAny<CreateInventoryMovementCommand>(), It.IsAny<CancellationToken>()))
            .Returns<CreateInventoryMovementCommand, CancellationToken>((cmd, ct) => createMovHandler.Handle(cmd, ct));

        mockMediator.Setup(m => m.Send(It.IsAny<ApproveInventoryMovementCommand>(), It.IsAny<CancellationToken>()))
            .Returns<ApproveInventoryMovementCommand, CancellationToken>((cmd, ct) => approveMovHandler.Handle(cmd, ct));

        var approveCountHandler = new ApprovePhysicalCountCommandHandler(context, mockMediator.Object);

        // Act
        var result = await approveCountHandler.Handle(new ApprovePhysicalCountCommand { Id = countId }, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var approvedCount = await context.PhysicalCounts.FindAsync(countId);
        approvedCount!.Status.Should().Be(PhysicalCountStatus.Approved);
        approvedCount.AdjustmentMovementId.Should().NotBeNull();

        // Warehouse balance should be updated from 100 to 90 (due to shortage adjustment)
        var bal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 1 && b.WarehouseId == 1);
        bal!.Quantity.Should().Be(90);
    }

    [Fact]
    public async Task ApprovePhysicalCount_WithBatchTrackedItem_ShouldPreserveBatchInAdjustment()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item
        {
            Id = 2,
            ItemCode = "ITEM-BATCH-PC",
            NameAr = "صنف دفعة جرد",
            PrimaryUOMId = 1,
            IsBatchTracked = true,
            TrackInventory = true,
            IsActive = true
        };
        var batch = new ItemBatch
        {
            Id = 20,
            ItemId = 2,
            BatchNumber = "BATCH-PC-01",
            IsActive = true
        };
        var balance = new ItemWarehouseBalance
        {
            WarehouseId = 1,
            ItemId = 2,
            Quantity = 50,
            AverageCost = 30,
            TotalValue = 1500
        };
        var batchBalance = new ItemBatchBalance
        {
            ItemBatchId = 20,
            ItemBatch = batch,
            WarehouseId = 1,
            Quantity = 50
        };

        context.Items.Add(item);
        context.ItemBatches.Add(batch);
        context.ItemWarehouseBalances.Add(balance);
        context.ItemBatchBalances.Add(batchBalance);
        await context.SaveChangesAsync();

        var createHandler = new CreatePhysicalCountCommandHandler(context);
        var countId = await createHandler.Handle(new CreatePhysicalCountCommand { WarehouseId = 1 }, CancellationToken.None);

        var updateHandler = new UpdatePhysicalCountCommandHandler(context);
        await updateHandler.Handle(new UpdatePhysicalCountCommand
        {
            Id = countId,
            Lines = new List<PhysicalCountLineInput>
            {
                new PhysicalCountLineInput { ItemId = 2, CountedQuantity = 40, ItemBatchId = 20 }
            }
        }, CancellationToken.None);

        var mockMediator = new Mock<IMediator>();
        var createMovHandler = new CreateInventoryMovementCommandHandler(context);
        var approveMovHandler = new ApproveInventoryMovementCommandHandler(context);

        mockMediator.Setup(m => m.Send(It.IsAny<CreateInventoryMovementCommand>(), It.IsAny<CancellationToken>()))
            .Returns<CreateInventoryMovementCommand, CancellationToken>((cmd, ct) => createMovHandler.Handle(cmd, ct));

        mockMediator.Setup(m => m.Send(It.IsAny<ApproveInventoryMovementCommand>(), It.IsAny<CancellationToken>()))
            .Returns<ApproveInventoryMovementCommand, CancellationToken>((cmd, ct) => approveMovHandler.Handle(cmd, ct));

        var approveCountHandler = new ApprovePhysicalCountCommandHandler(context, mockMediator.Object);

        // Act
        var result = await approveCountHandler.Handle(new ApprovePhysicalCountCommand { Id = countId }, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var approvedCount = await context.PhysicalCounts.FindAsync(countId);
        approvedCount!.Status.Should().Be(PhysicalCountStatus.Approved);

        // Verify warehouse balance and batch balance both deducted to 40
        var bal = await context.ItemWarehouseBalances.FirstOrDefaultAsync(b => b.ItemId == 2 && b.WarehouseId == 1);
        bal!.Quantity.Should().Be(40);

        var bBal = await context.ItemBatchBalances.FirstOrDefaultAsync(b => b.ItemBatchId == 20 && b.WarehouseId == 1);
        bBal!.Quantity.Should().Be(40);
    }
}
