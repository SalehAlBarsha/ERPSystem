using ERPSystem.Application.Inventory.Movements.Commands;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests;

public class InventoryJournalEntryTests
{
    [Theory]
    [InlineData(MovementType.GoodsReceipt)]
    [InlineData(MovementType.StockAddition)]
    [InlineData(MovementType.GoodsIssue)]
    [InlineData(MovementType.StockTransfer)]
    [InlineData(MovementType.ShortageAdjustment)]
    [InlineData(MovementType.OverageAdjustment)]
    [InlineData(MovementType.OpeningBalance)]
    [InlineData(MovementType.PurchaseReturn)]
    [InlineData(MovementType.SalesReturn)]
    public async Task CreateJournalEntry_ShouldGenerateBalancedJournalEntry_ForEveryMovementType(MovementType movementType)
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var movement = new InventoryMovement
        {
            Id = (int)movementType + 100,
            MovementNumber = $"TEST-MOV-{(int)movementType}",
            MovementType = movementType,
            MovementDate = DateTime.Today,
            Description = $"اختبار القيد للحركة {movementType}",
            WarehouseId = 1,
            DestinationWarehouseId = movementType == MovementType.StockTransfer ? 2 : null,
            Status = MovementStatus.Approved,
            Lines = new List<InventoryMovementLine>
            {
                new InventoryMovementLine
                {
                    ItemId = 1,
                    Quantity = 5,
                    UnitCost = 100,
                    TotalCost = 500
                }
            }
        };
        context.InventoryMovements.Add(movement);
        await context.SaveChangesAsync();

        // Act
        await InventoryJournalEntryHelper.CreateJournalEntry(context, movement, CancellationToken.None);

        // Assert
        var createdJe = await context.JournalEntries.Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == movement.JournalEntryId);
        createdJe.Should().NotBeNull();
        createdJe!.Status.Should().Be(JournalEntryStatus.Posted);
        createdJe.Lines.Should().HaveCountGreaterThanOrEqualTo(2);

        var totalDebit = createdJe.Lines.Sum(l => l.DebitAmount);
        var totalCredit = createdJe.Lines.Sum(l => l.CreditAmount);

        // General Ledger rule: Debit must equal Credit
        totalDebit.Should().Be(500);
        totalCredit.Should().Be(500);
        totalDebit.Should().Be(totalCredit);
    }

    [Fact]
    public async Task ReverseJournalEntry_ShouldCreateReversingJournalEntryWithFlippedDebitsAndCredits()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var movement = new InventoryMovement
        {
            Id = 999,
            MovementNumber = $"TEST-REVERSE-MOV",
            MovementType = MovementType.GoodsIssue,
            MovementDate = DateTime.Today,
            Description = "إذن صرف للاختبار العكسي",
            WarehouseId = 1,
            Status = MovementStatus.Approved,
            Lines = new List<InventoryMovementLine>
            {
                new InventoryMovementLine
                {
                    ItemId = 1,
                    Quantity = 2,
                    UnitCost = 300,
                    TotalCost = 600
                }
            }
        };
        context.InventoryMovements.Add(movement);
        await context.SaveChangesAsync();

        // 1. Post original journal entry
        await InventoryJournalEntryHelper.CreateJournalEntry(context, movement, CancellationToken.None);
        var originalJeId = movement.JournalEntryId!.Value;

        // 2. Reverse journal entry
        await InventoryJournalEntryHelper.ReverseJournalEntry(context, originalJeId, CancellationToken.None);

        // Assert
        var allEntries = await context.JournalEntries.Include(j => j.Lines).ToListAsync();
        allEntries.Should().HaveCount(2);

        var originalJe = allEntries.First(j => j.Id == originalJeId);
        var reverseJe = allEntries.First(j => j.Id != originalJeId);

        reverseJe.Description.Should().Contain(originalJe.EntryNumber);

        // Verify debits in reverse entry equal credits in original entry
        foreach (var origLine in originalJe.Lines)
        {
            var matchingReverseLine = reverseJe.Lines.FirstOrDefault(l => l.AccountId == origLine.AccountId);
            matchingReverseLine.Should().NotBeNull();
            matchingReverseLine!.DebitAmount.Should().Be(origLine.CreditAmount);
            matchingReverseLine.CreditAmount.Should().Be(origLine.DebitAmount);
        }
    }

    [Fact]
    public async Task CreateCompoundAdjustmentJournalEntry_ShouldGenerateSingleBalancedCompoundJournalEntry()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var shortageMov = new InventoryMovement
        {
            Id = 881,
            MovementNumber = "ADJ-S-001",
            MovementType = MovementType.ShortageAdjustment,
            MovementDate = DateTime.Today,
            Description = "تسوية عجز جردي",
            Reference = "REF-MIXED-100",
            WarehouseId = 1,
            Status = MovementStatus.Approved,
            Lines = new List<InventoryMovementLine>
            {
                new InventoryMovementLine { ItemId = 1, Quantity = 2, UnitCost = 100, TotalCost = 200 }
            }
        };

        var overageMov = new InventoryMovement
        {
            Id = 882,
            MovementNumber = "ADJ-O-001",
            MovementType = MovementType.OverageAdjustment,
            MovementDate = DateTime.Today,
            Description = "تسوية زيادة جردي",
            Reference = "REF-MIXED-100",
            WarehouseId = 1,
            Status = MovementStatus.Approved,
            Lines = new List<InventoryMovementLine>
            {
                new InventoryMovementLine { ItemId = 1, Quantity = 5, UnitCost = 100, TotalCost = 500 }
            }
        };

        context.InventoryMovements.AddRange(shortageMov, overageMov);
        await context.SaveChangesAsync();

        // Act: Create compound journal entry for both shortage and overage
        var compoundJe = await InventoryJournalEntryHelper.CreateCompoundAdjustmentJournalEntry(
            context,
            shortageMov,
            overageMov,
            CancellationToken.None);

        // Assert
        compoundJe.Should().NotBeNull();
        compoundJe.Status.Should().Be(JournalEntryStatus.Posted);
        compoundJe.Lines.Should().HaveCount(4); // Dr Inventory, Cr Gain, Dr Loss, Cr Inventory

        var totalDebit = compoundJe.Lines.Sum(l => l.DebitAmount);
        var totalCredit = compoundJe.Lines.Sum(l => l.CreditAmount);

        // Total debit must equal total credit: 500 + 200 = 700
        totalDebit.Should().Be(700);
        totalCredit.Should().Be(700);
        totalDebit.Should().Be(totalCredit);

        // Both movements must point to the SAME compound journal entry!
        shortageMov.JournalEntryId.Should().Be(compoundJe.Id);
        overageMov.JournalEntryId.Should().Be(compoundJe.Id);
    }
}
