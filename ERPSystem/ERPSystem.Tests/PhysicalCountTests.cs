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
}
