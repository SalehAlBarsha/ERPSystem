using ERPSystem.Application.Inventory.ItemCategories.Commands;
using ERPSystem.Application.Inventory.UnitsOfMeasure.Commands;
using ERPSystem.Domain.Inventory.Entities;
using FluentAssertions;
using Xunit;

namespace ERPSystem.Tests;

public class ItemCategoryAndUomTests
{
    [Fact]
    public async Task CreateCategory_ShouldSucceed_AndPreventParentSelfReference()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var createHandler = new CreateItemCategoryCommandHandler(context);
        var updateHandler = new UpdateItemCategoryCommandHandler(context);

        var parentId = await createHandler.Handle(new CreateItemCategoryCommand
        {
            Code = "CAT-01",
            NameAr = "الإلكترونيات",
            NameEn = "Electronics"
        }, CancellationToken.None);

        // Act & Assert
        parentId.Should().BeGreaterThan(0);

        // Prevent setting category as parent of itself
        var updateCommand = new UpdateItemCategoryCommand
        {
            Id = parentId,
            Code = "CAT-01",
            NameAr = "الإلكترونيات",
            NameEn = "Electronics",
            ParentCategoryId = parentId,
            IsActive = true
        };

        var act = async () => await updateHandler.Handle(updateCommand, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*لا يمكن جعل التصنيف أباً لنفسه*");
    }

    [Fact]
    public async Task DeleteCategory_ShouldThrow_WhenHasSubCategories()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var createHandler = new CreateItemCategoryCommandHandler(context);
        var deleteHandler = new DeleteItemCategoryCommandHandler(context);

        var parentId = await createHandler.Handle(new CreateItemCategoryCommand
        {
            Code = "CAT-MAIN",
            NameAr = "تصنيف رئيسي",
            NameEn = "Main Category"
        }, CancellationToken.None);

        await createHandler.Handle(new CreateItemCategoryCommand
        {
            Code = "CAT-SUB",
            NameAr = "تصنيف فرعي",
            NameEn = "Sub Category",
            ParentCategoryId = parentId
        }, CancellationToken.None);

        // Act & Assert
        var act = async () => await deleteHandler.Handle(new DeleteItemCategoryCommand { Id = parentId }, CancellationToken.None);
        await act.Should().ThrowAsync<Exception>().WithMessage("*يحتوي على تصنيفات فرعية*");
    }

    [Fact]
    public async Task UnitOfMeasure_CreateAndUpdate_ShouldWorkCorrectly()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var createHandler = new CreateUnitOfMeasureCommandHandler(context);
        var updateHandler = new UpdateUnitOfMeasureCommandHandler(context);

        // Act
        var uomId = await createHandler.Handle(new CreateUnitOfMeasureCommand
        {
            Code = "PCS",
            NameAr = "حبة",
            NameEn = "Piece"
        }, CancellationToken.None);

        var updateSuccess = await updateHandler.Handle(new UpdateUnitOfMeasureCommand
        {
            Id = uomId,
            Code = "PCS-NEW",
            NameAr = "قطعة",
            NameEn = "Piece Updated",
            IsActive = true
        }, CancellationToken.None);

        // Assert
        uomId.Should().BeGreaterThan(0);
        updateSuccess.Should().BeTrue();
        var uom = await context.UnitsOfMeasure.FindAsync(uomId);
        uom!.Code.Should().Be("PCS-NEW");
    }
}
