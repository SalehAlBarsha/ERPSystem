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
}
