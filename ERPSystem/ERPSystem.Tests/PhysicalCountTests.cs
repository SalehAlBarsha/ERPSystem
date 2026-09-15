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

    [Fact]
    public async Task CreatePhysicalCount_WithScopeMovedOnly_ShouldFilterCorrectly()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var itemMoved = new Item
        {
            Id = 101,
            ItemCode = "ITEM-MOVED",
            NameAr = "صنف له رصيد",
            TrackInventory = true,
            IsActive = true,
            CurrentCost = 15
        };
        var itemNeverMoved = new Item
        {
            Id = 102,
            ItemCode = "ITEM-NEVER",
            NameAr = "صنف لم يتحرك",
            TrackInventory = true,
            IsActive = true,
            CurrentCost = 25
        };
        context.Items.AddRange(itemMoved, itemNeverMoved);
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            WarehouseId = 1,
            ItemId = 101,
            Quantity = 50,
            AverageCost = 15
        });
        await context.SaveChangesAsync();

        var handler = new CreatePhysicalCountCommandHandler(context);

        // Act 1: MovedOnly
        var countMovedId = await handler.Handle(new CreatePhysicalCountCommand
        {
            WarehouseId = 1,
            Scope = "MovedOnly"
        }, CancellationToken.None);

        // Act 2: All
        var countAllId = await handler.Handle(new CreatePhysicalCountCommand
        {
            WarehouseId = 1,
            Scope = "All"
        }, CancellationToken.None);

        // Assert
        var countMoved = await context.PhysicalCounts.Include(c => c.Lines).FirstAsync(c => c.Id == countMovedId);
        countMoved.Lines.Should().HaveCount(1);
        countMoved.Lines.First().ItemId.Should().Be(101);

        var countAll = await context.PhysicalCounts.Include(c => c.Lines).FirstAsync(c => c.Id == countAllId);
        countAll.Lines.Should().HaveCount(2);
        var unstockedLine = countAll.Lines.First(l => l.ItemId == 102);
        unstockedLine.SystemQuantity.Should().Be(0);
        unstockedLine.UnitCost.Should().Be(25);
    }

    [Fact]
    public async Task UpdatePhysicalCount_WithCustomUnitCost_ShouldReflectFinancialSummaries()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var itemA = new Item { Id = 201, ItemCode = "A", NameAr = "صنف أ", TrackInventory = true, IsActive = true, CurrentCost = 50 };
        var itemB = new Item { Id = 202, ItemCode = "B", NameAr = "صنف ب", TrackInventory = true, IsActive = true, CurrentCost = 20 };
        context.Items.AddRange(itemA, itemB);
        context.ItemWarehouseBalances.AddRange(
            new ItemWarehouseBalance { WarehouseId = 1, ItemId = 201, Quantity = 10, AverageCost = 50 },
            new ItemWarehouseBalance { WarehouseId = 1, ItemId = 202, Quantity = 5, AverageCost = 20 }
        );
        await context.SaveChangesAsync();

        var createHandler = new CreatePhysicalCountCommandHandler(context);
        var countId = await createHandler.Handle(new CreatePhysicalCountCommand { WarehouseId = 1, Scope = "All" }, CancellationToken.None);

        var updateHandler = new UpdatePhysicalCountCommandHandler(context);
        await updateHandler.Handle(new UpdatePhysicalCountCommand
        {
            Id = countId,
            Lines = new List<PhysicalCountLineInput>
            {
                new PhysicalCountLineInput { ItemId = 201, CountedQuantity = 8, UnitCost = 50 }, // Shortage: -2 * 50 = -100
                new PhysicalCountLineInput { ItemId = 202, CountedQuantity = 9, UnitCost = 30 }  // Overage: +4 * 30 = +120 (Custom price: 30)
            }
        }, CancellationToken.None);

        // Act
        var queryHandler = new GetPhysicalCountByIdQueryHandler(context);
        var result = await queryHandler.Handle(new GetPhysicalCountByIdQuery { Id = countId }, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        var lineA = result!.Lines.First(l => l.ItemId == 201);
        lineA.DifferenceType.Should().Be("عجز");
        lineA.DifferenceQuantity.Should().Be(-2);
        lineA.DifferenceValue.Should().Be(-100);

        var lineB = result.Lines.First(l => l.ItemId == 202);
        lineB.DifferenceType.Should().Be("زيادة");
        lineB.DifferenceQuantity.Should().Be(4);
        lineB.UnitCost.Should().Be(30);
        lineB.DifferenceValue.Should().Be(120);

        result.TotalShortageQuantity.Should().Be(2);
        result.TotalShortageValue.Should().Be(100);
        result.TotalOverageQuantity.Should().Be(4);
        result.TotalOverageValue.Should().Be(120);
        result.NetVarianceValue.Should().Be(20); // 120 - 100
    }

    [Fact]
    public async Task ExportAndImportPhysicalCountExcel_ShouldSuccessfullyProcessFile()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 301, ItemCode = "XL-01", NameAr = "صنف إكسيل", TrackInventory = true, IsActive = true, CurrentCost = 10 };
        context.Items.Add(item);
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance { WarehouseId = 1, ItemId = 301, Quantity = 20, AverageCost = 10 });
        await context.SaveChangesAsync();

        var createHandler = new CreatePhysicalCountCommandHandler(context);
        var countId = await createHandler.Handle(new CreatePhysicalCountCommand { WarehouseId = 1 }, CancellationToken.None);

        // Act 1: Export
        var exportHandler = new ExportPhysicalCountExcelQueryHandler(context);
        var exportResult = await exportHandler.Handle(new ExportPhysicalCountExcelQuery { Id = countId }, CancellationToken.None);

        // Assert Export
        exportResult.Should().NotBeNull();
        exportResult.Should().NotBeEmpty();

        // Act 2: Import the exported stream with updated counted quantity & unit cost
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(exportResult));
        var ws = workbook.Worksheet(1);
        // Find row for XL-01 and set counted quantity to 25 and unit cost to 12
        var itemRow = ws.RowsUsed().First(r => r.Cell(1).GetString().Trim() == "XL-01");
        itemRow.Cell(6).Value = 12; // سعر التكلفة
        itemRow.Cell(7).Value = 25; // الكمية الفعلية المجرودة
        itemRow.Cell(10).Value = "تم الجرد بواسطة إكسيل"; // ملاحظات

        using var modifiedStream = new MemoryStream();
        workbook.SaveAs(modifiedStream);

        var importHandler = new ImportPhysicalCountExcelCommandHandler(context);
        var importResult = await importHandler.Handle(new ImportPhysicalCountExcelCommand
        {
            Id = countId,
            FileContent = modifiedStream.ToArray()
        }, CancellationToken.None);

        // Assert Import
        importResult.Success.Should().BeTrue();
        importResult.UpdatedLinesCount.Should().Be(1);

        var queryHandler = new GetPhysicalCountByIdQueryHandler(context);
        var countDto = await queryHandler.Handle(new GetPhysicalCountByIdQuery { Id = countId }, CancellationToken.None);
        var importedLine = countDto!.Lines.First(l => l.ItemId == 301);
        importedLine.CountedQuantity.Should().Be(25);
        importedLine.UnitCost.Should().Be(12);
        importedLine.DifferenceQuantity.Should().Be(5);
        importedLine.DifferenceType.Should().Be("زيادة");
        importedLine.Notes.Should().Be("تم الجرد بواسطة إكسيل");
    }

    [Fact]
    public async Task DeletePhysicalCount_WhenDraftOrInProgress_ShouldDeleteSessionAndLines()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 401, ItemCode = "DEL-01", NameAr = "صنف الحذف", TrackInventory = true, IsActive = true };
        context.Items.Add(item);
        await context.SaveChangesAsync();

        var createHandler = new CreatePhysicalCountCommandHandler(context);
        var countId = await createHandler.Handle(new CreatePhysicalCountCommand { WarehouseId = 1 }, CancellationToken.None);

        // Act
        var deleteHandler = new DeletePhysicalCountCommandHandler(context);
        var result = await deleteHandler.Handle(new DeletePhysicalCountCommand { Id = countId }, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var count = await context.PhysicalCounts.FindAsync(countId);
        count.Should().BeNull();
        var lines = await context.PhysicalCountLines.Where(l => l.PhysicalCountId == countId).ToListAsync();
        lines.Should().BeEmpty();
    }

    [Fact]
    public async Task DeletePhysicalCount_WhenApproved_ShouldThrowException()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var item = new Item { Id = 402, ItemCode = "DEL-02", NameAr = "صنف معتمد", TrackInventory = true, IsActive = true };
        context.Items.Add(item);
        var count = new PhysicalCount
        {
            Id = 999,
            CountNumber = "PC-999",
            WarehouseId = 1,
            Status = PhysicalCountStatus.Approved
        };
        context.PhysicalCounts.Add(count);
        await context.SaveChangesAsync();

        // Act & Assert
        var deleteHandler = new DeletePhysicalCountCommandHandler(context);
        var act = async () => await deleteHandler.Handle(new DeletePhysicalCountCommand { Id = 999 }, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*لا يمكن حذف جلسة جرد تم اعتمادها*");
    }

    [Fact]
    public async Task CancelPhysicalCount_ShouldUpdateStatusToCancelled()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var count = new PhysicalCount
        {
            Id = 888,
            CountNumber = "PC-888",
            WarehouseId = 1,
            Status = PhysicalCountStatus.InProgress
        };
        context.PhysicalCounts.Add(count);
        await context.SaveChangesAsync();

        // Act
        var cancelHandler = new CancelPhysicalCountCommandHandler(context);
        var result = await cancelHandler.Handle(new CancelPhysicalCountCommand { Id = 888, Reason = "تم تأجيل الجرد" }, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var updated = await context.PhysicalCounts.FindAsync(888);
        updated!.Status.Should().Be(PhysicalCountStatus.Cancelled);
        updated.Notes.Should().Contain("تم تأجيل الجرد");
    }
}
