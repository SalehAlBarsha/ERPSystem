using System.Collections.Generic;

namespace ERPSystem.Application.POS.DTOs;

public class PosProductDto
{
    public int Id { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Barcode { get; set; }
    public List<string> AdditionalBarcodes { get; set; } = new();
    public int? CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int PrimaryUOMId { get; set; }
    public string PrimaryUOMCode { get; set; } = string.Empty;
    public string PrimaryUOMName { get; set; } = string.Empty;
    public int? SecondaryUOMId { get; set; }
    public string? SecondaryUOMCode { get; set; }
    public string? SecondaryUOMName { get; set; }
    public decimal ConversionFactor { get; set; } = 1m;
    
    // تفاصيل الأسعار
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
    
    // تفاصيل المخزون
    public bool TrackInventory { get; set; }
    public bool IsBatchTracked { get; set; }
    public bool IsSerialTracked { get; set; }
    public decimal AvailableQuantity { get; set; }
}
