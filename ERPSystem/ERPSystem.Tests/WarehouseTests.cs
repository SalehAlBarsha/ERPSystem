using ERPSystem.Application.Inventory.Warehouses.Commands;
using ERPSystem.Domain.Inventory.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests;

public class WarehouseTests
{
    [Fact]
    public async Task CreateWarehouse_ShouldAddWarehouse_WhenCodeIsUnique()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new CreateWarehouseCommandHandler(context);
        var command = new CreateWarehouseCommand
        {
            Code = "WH-NEW",
            NameAr = "مستودع جديد",
            NameEn = "New Warehouse",
            Address = "Riyadh",
            InventoryAccountId = 101
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeGreaterThan(0);
        var created = await context.Warehouses.FindAsync(result);
        created.Should().NotBeNull();
        created!.Code.Should().Be("WH-NEW");
        created.NameAr.Should().Be("مستودع جديد");
    }

    [Fact]
    public async Task CreateWarehouse_ShouldThrow_WhenCodeAlreadyExists()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new CreateWarehouseCommandHandler(context);
        var command = new CreateWarehouseCommand
        {
            Code = "WH-01", // Already seeded in TestDbContextFactory
            NameAr = "مستودع مكرر",
            NameEn = "Duplicate Warehouse"
        };

        // Act & Assert
        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*كود المستودع موجود مسبقاً*");
    }

    [Fact]
    public async Task UpdateWarehouse_ShouldUpdateDetailsSuccessfully()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var handler = new UpdateWarehouseCommandHandler(context);
        var command = new UpdateWarehouseCommand
        {
            Id = 2,
            Code = "WH-02-UPDATED",
            NameAr = "مستودع معدل",
            NameEn = "Updated Warehouse",
            IsActive = true
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var updated = await context.Warehouses.FindAsync(2);
        updated!.Code.Should().Be("WH-02-UPDATED");
        updated.NameAr.Should().Be("مستودع معدل");
    }

    [Fact]
    public async Task DeleteWarehouse_ShouldPreventDeletion_WhenHasBalances()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        context.ItemWarehouseBalances.Add(new ItemWarehouseBalance
        {
            WarehouseId = 1,
            ItemId = 1,
            Quantity = 10,
            AverageCost = 50,
            TotalValue = 500
        });
        await context.SaveChangesAsync();

        var handler = new DeleteWarehouseCommandHandler(context);
        var command = new DeleteWarehouseCommand { Id = 1 };

        // Act & Assert
        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*يحتوي على أرصدة*");
    }
}
