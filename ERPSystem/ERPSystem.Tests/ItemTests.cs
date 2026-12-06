using ERPSystem.Application.Inventory.Items.Commands;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests;

public class ItemTests
{
    [Fact]
    public async Task CreateItem_ShouldAddStandardItemWithBarcodes()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new CreateItemCommandHandler(context);
        var command = new CreateItemCommand
        {
            ItemCode = "ITEM-01",
            NameAr = "حاسوب محمول",
            NameEn = "Laptop",
            Barcode = "123456789",
            ItemType = ItemType.FinishedProduct,
            PrimaryUOMId = 1,
            TrackInventory = true,
            IsBatchTracked = false,
            IsSerialTracked = true,
            Barcodes = new List<ItemBarcodeDto>
            {
                new ItemBarcodeDto { Barcode = "987654321", UnitOfMeasureId = 1, Description = "Secondary Barcode" }
            }
        };

        // Act
        var itemId = await handler.Handle(command, CancellationToken.None);

        // Assert
        itemId.Should().BeGreaterThan(0);
        var item = await context.Items.Include(i => i.Barcodes).FirstOrDefaultAsync(i => i.Id == itemId);
        item.Should().NotBeNull();
        item!.ItemCode.Should().Be("ITEM-01");
        item.IsSerialTracked.Should().BeTrue();
        item.Barcodes.Should().HaveCount(1);
        item.Barcodes.First().Barcode.Should().Be("987654321");
    }

    [Fact]
    public async Task CreateItem_ShouldThrow_WhenDuplicateBarcodeIsProvided()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new CreateItemCommandHandler(context);

        // Seed existing item with barcode "EXISTING-BARCODE"
        context.Items.Add(new Item
        {
            ItemCode = "ITEM-EXISTING",
            NameAr = "صنف قديم",
            NameEn = "Old Item",
            Barcode = "EXISTING-BARCODE",
            PrimaryUOMId = 1
        });
        await context.SaveChangesAsync();

        var command = new CreateItemCommand
        {
            ItemCode = "ITEM-NEW",
            NameAr = "صنف جديد",
            NameEn = "New Item",
            Barcode = "EXISTING-BARCODE", // Duplicate
            PrimaryUOMId = 1
        };

        // Act & Assert
        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*الباركود موجود مسبقاً*");
    }

    [Fact]
    public async Task ToggleBatchFreeze_ShouldFreezeAndUnfreezeBatch()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var batch = new ItemBatch
        {
            ItemId = 1,
            BatchNumber = "BATCH-2026",
            IsFrozen = false,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        context.ItemBatches.Add(batch);
        await context.SaveChangesAsync();

        var handler = new ToggleBatchFreezeCommandHandler(context);

        // Act 1: Freeze
        var isFrozen1 = await handler.Handle(new ToggleBatchFreezeCommand { BatchId = batch.Id }, CancellationToken.None);

        // Assert 1
        isFrozen1.Should().BeTrue();

        // Act 2: Unfreeze
        var isFrozen2 = await handler.Handle(new ToggleBatchFreezeCommand { BatchId = batch.Id }, CancellationToken.None);

        // Assert 2
        isFrozen2.Should().BeFalse();
    }

    [Fact]
    public async Task CreateItem_WithBothBatchAndSerialTracked_ShouldThrow()
    {
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new CreateItemCommandHandler(context);

        var act = async () => await handler.Handle(new CreateItemCommand
        {
            ItemCode = "INVALID-BOTH",
            NameAr = "صنف غير صالح",
            PrimaryUOMId = 1,
            IsBatchTracked = true,
            IsSerialTracked = true
        }, CancellationToken.None);

        await act.Should().ThrowAsync<Exception>().WithMessage("*لا يمكن تفعيل تتبع الدفعات وتتبع الأرقام التسلسلية معاً*");
    }
}
