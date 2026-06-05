using ERPSystem.Domain.Inventory.Enums;
using System;
using System.Collections.Generic;

namespace ERPSystem.Application.Inventory.PriceLists.DTOs;

public class PriceListDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PriceListType Type { get; set; }
    public string TypeName => Type == PriceListType.Fixed ? "ثابت" : "ديناميكي";
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }

    public decimal? MarkupPercentage { get; set; }
    public decimal? DiscountPercentage { get; set; }
    public int? BasePriceListId { get; set; }
    public string? BasePriceListName { get; set; }

    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    public List<PriceListItemDto> Items { get; set; } = new();
}

public class PriceListItemDto
{
    public int Id { get; set; }
    public int PriceListId { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemNameAr { get; set; } = string.Empty;
    public string? ItemNameEn { get; set; }
    public string? Barcode { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal? MinQuantity { get; set; }
    public decimal? MaxDiscount { get; set; }
}
