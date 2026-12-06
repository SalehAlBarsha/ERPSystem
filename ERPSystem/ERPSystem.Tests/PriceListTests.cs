using ERPSystem.Application.Inventory.PriceLists.Commands;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests;

public class PriceListTests
{
    [Fact]
    public async Task CreatePriceList_ShouldResetExistingDefault_WhenNewDefaultSet()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        var createHandler = new CreatePriceListCommandHandler(context);

        var list1Id = await createHandler.Handle(new CreatePriceListCommand
        {
            Code = "PL-RETAIL",
            NameAr = "سعر التجزئة",
            Type = PriceListType.Fixed,
            IsDefault = true
        }, CancellationToken.None);

        // Act: Create another price list as default
        var list2Id = await createHandler.Handle(new CreatePriceListCommand
        {
            Code = "PL-WHOLESALE",
            NameAr = "سعر الجملة",
            Type = PriceListType.Fixed,
            IsDefault = true
        }, CancellationToken.None);

        // Assert
        var list1 = await context.PriceLists.FindAsync(list1Id);
        var list2 = await context.PriceLists.FindAsync(list2Id);

        list1!.IsDefault.Should().BeFalse();
        list2!.IsDefault.Should().BeTrue();
    }

    [Fact]
    public async Task SetPriceListItems_ShouldReplaceExistingItems()
    {
        // Arrange
        using var context = TestDbContextFactory.CreateDbContext();
        context.Items.Add(new Item { Id = 10, ItemCode = "ITEM-10", NameAr = "صنف 10", PrimaryUOMId = 1 });
        context.PriceLists.Add(new PriceList { Id = 1, Code = "PL-01", NameAr = "قائمة أسعار" });
        await context.SaveChangesAsync();

        var handler = new SetPriceListItemsCommandHandler(context);
        var command = new SetPriceListItemsCommand
        {
            PriceListId = 1,
            Items = new List<PriceListItemDto>
            {
                new PriceListItemDto { ItemId = 10, UnitPrice = 150.00m, MinQuantity = 1, MaxDiscount = 10.00m }
            }
        };

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
        var priceListItems = await context.PriceListItems.Where(p => p.PriceListId == 1).ToListAsync();
        priceListItems.Should().HaveCount(1);
        priceListItems.First().UnitPrice.Should().Be(150.00m);
    }

    [Fact]
    public void CalculatePrice_DynamicPriceList_ShouldApplyDecimalMarkupAndGuardCycles()
    {
        var item = new Item { Id = 1, ItemCode = "I1", NameAr = "صنف", CurrentCost = 100m };
        var baseList = new PriceList { Id = 1, Code = "BASE", NameAr = "أساسية", Type = PriceListType.Fixed };
        var dynamicList = new PriceList
        {
            Id = 2,
            Code = "DYN",
            NameAr = "ديناميكية",
            Type = PriceListType.Dynamic,
            BasePriceListId = 1,
            MarkupPercentage = 0.20m // 20%
        };
        var items = new List<PriceListItem> { new PriceListItem { PriceListId = 1, ItemId = 1, UnitPrice = 200m } };
        var lists = new List<PriceList> { baseList, dynamicList };

        var price = ERPSystem.Application.POS.Queries.PosOrderQueriesHelper.CalculatePrice(item, dynamicList, items, lists);
        price.Should().Be(240m); // 200 * 1.20 = 240

        // Cycle guard check
        baseList.Type = PriceListType.Dynamic;
        baseList.BasePriceListId = 2;
        var cyclicPrice = ERPSystem.Application.POS.Queries.PosOrderQueriesHelper.CalculatePrice(item, dynamicList, items, lists);
        cyclicPrice.Should().Be(0m);
    }
}
