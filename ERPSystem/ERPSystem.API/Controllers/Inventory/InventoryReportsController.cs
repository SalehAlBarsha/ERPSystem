using ERPSystem.Application.Inventory.Reports.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/reports")]
[Authorize(Policy = "InventoryReports.View")]
public class InventoryReportsController : ControllerBase
{
    private readonly IMediator _mediator;
    public InventoryReportsController(IMediator mediator) => _mediator = mediator;

    [HttpGet("stock-balance")]
    public async Task<IActionResult> StockBalance([FromQuery] int? warehouseId, [FromQuery] int? categoryId, [FromQuery] int? itemId)
        => Ok(await _mediator.Send(new GetStockBalanceReportQuery { WarehouseId = warehouseId, CategoryId = categoryId, ItemId = itemId }));

    [HttpGet("item-movement")]
    public async Task<IActionResult> ItemMovement([FromQuery] int itemId, [FromQuery] int? warehouseId, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        => Ok(await _mediator.Send(new GetItemMovementReportQuery { ItemId = itemId, WarehouseId = warehouseId, FromDate = fromDate ?? DateTime.Today.AddMonths(-1), ToDate = toDate ?? DateTime.Today }));

    [HttpGet("reorder-point")]
    public async Task<IActionResult> ReorderPoint([FromQuery] int? warehouseId = null)
        => Ok(await _mediator.Send(new GetReorderPointReportQuery { WarehouseId = warehouseId }));

    [HttpGet("slow-moving")]
    public async Task<IActionResult> SlowMoving([FromQuery] int daysThreshold = 90, [FromQuery] int? warehouseId = null)
        => Ok(await _mediator.Send(new GetSlowMovingItemsReportQuery { DaysThreshold = daysThreshold, WarehouseId = warehouseId }));

    [HttpGet("valuation")]
    public async Task<IActionResult> Valuation([FromQuery] int? warehouseId, [FromQuery] int? categoryId)
        => Ok(await _mediator.Send(new GetInventoryValuationReportQuery { WarehouseId = warehouseId, CategoryId = categoryId }));

    [HttpGet("batch-expiry")]
    public async Task<IActionResult> BatchExpiry([FromQuery] int daysThreshold = 30, [FromQuery] int? warehouseId = null)
        => Ok(await _mediator.Send(new GetBatchExpiryReportQuery { DaysThreshold = daysThreshold, WarehouseId = warehouseId }));

    [HttpGet("reserved-stock")]
    public async Task<IActionResult> ReservedStock([FromQuery] int? warehouseId)
        => Ok(await _mediator.Send(new GetReservedStockDetailsQuery { WarehouseId = warehouseId }));

    [HttpGet("export-stock-balance")]
    public async Task<IActionResult> ExportStockBalance([FromQuery] int? warehouseId, [FromQuery] int? categoryId, [FromQuery] int? itemId)
    {
        var data = await _mediator.Send(new GetStockBalanceReportQuery { WarehouseId = warehouseId, CategoryId = categoryId, ItemId = itemId });

        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("تقرير رصيد المخزون");

        // Headers
        worksheet.Cell(1, 1).Value = "كود الصنف";
        worksheet.Cell(1, 2).Value = "اسم الصنف";
        worksheet.Cell(1, 3).Value = "الفئة";
        worksheet.Cell(1, 4).Value = "المستودع";
        worksheet.Cell(1, 5).Value = "الوحدة";
        worksheet.Cell(1, 6).Value = "الكمية الإجمالية";
        worksheet.Cell(1, 7).Value = "الكمية المحجوزة";
        worksheet.Cell(1, 8).Value = "الكمية المتاحة";
        worksheet.Cell(1, 9).Value = "متوسط التكلفة";
        worksheet.Cell(1, 10).Value = "إجمالي القيمة";

        var headerRange = worksheet.Range("A1:J1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#1F497D");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        int row = 2;
        foreach (var item in data)
        {
            worksheet.Cell(row, 1).Value = item.ItemCode;
            worksheet.Cell(row, 2).Value = item.ItemName;
            worksheet.Cell(row, 3).Value = item.CategoryName ?? "";
            worksheet.Cell(row, 4).Value = item.WarehouseName;
            worksheet.Cell(row, 5).Value = item.UOMName;
            worksheet.Cell(row, 6).Value = item.Quantity;
            worksheet.Cell(row, 7).Value = item.ReservedQuantity;
            worksheet.Cell(row, 8).Value = item.AvailableQuantity;
            worksheet.Cell(row, 9).Value = item.AverageCost;
            worksheet.Cell(row, 10).Value = item.TotalValue;
            row++;
        }

        worksheet.Columns().AdjustToContents(1, 50);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var content = stream.ToArray();

        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "StockBalanceReport.xlsx");
    }

    [HttpGet("export-item-movement")]
    public async Task<IActionResult> ExportItemMovement([FromQuery] int itemId, [FromQuery] int? warehouseId, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
    {
        var data = await _mediator.Send(new GetItemMovementReportQuery
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            FromDate = fromDate ?? DateTime.Today.AddMonths(-1),
            ToDate = toDate ?? DateTime.Today
        });

        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("حركة الصنف");
        worksheet.RightToLeft = true;

        worksheet.Cell(1, 1).Value = "التاريخ";
        worksheet.Cell(1, 2).Value = "رقم الحركة";
        worksheet.Cell(1, 3).Value = "النوع";
        worksheet.Cell(1, 4).Value = "المستودع";
        worksheet.Cell(1, 5).Value = "وارد (+)";
        worksheet.Cell(1, 6).Value = "صادر (-)";
        worksheet.Cell(1, 7).Value = "الرصيد المتحرك";
        worksheet.Cell(1, 8).Value = "تكلفة الوحدة";
        worksheet.Cell(1, 9).Value = "التكلفة الإجمالية";
        worksheet.Cell(1, 10).Value = "البيان";

        var headerRange = worksheet.Range("A1:J1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#1F497D");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        int row = 2;
        foreach (var item in data)
        {
            worksheet.Cell(row, 1).Value = item.MovementDate.ToString("yyyy-MM-dd");
            worksheet.Cell(row, 2).Value = item.MovementNumber;
            worksheet.Cell(row, 3).Value = item.MovementTypeName;
            worksheet.Cell(row, 4).Value = item.WarehouseName;
            worksheet.Cell(row, 5).Value = item.InQuantity;
            worksheet.Cell(row, 6).Value = item.OutQuantity;
            worksheet.Cell(row, 7).Value = item.RunningBalance;
            worksheet.Cell(row, 8).Value = item.UnitCost;
            worksheet.Cell(row, 9).Value = item.TotalCost;
            worksheet.Cell(row, 10).Value = item.Description ?? "";
            row++;
        }

        worksheet.Columns().AdjustToContents(1, 50);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"ItemMovement_{itemId}.xlsx");
    }

    [HttpGet("export-valuation")]
    public async Task<IActionResult> ExportValuation([FromQuery] int? warehouseId, [FromQuery] int? categoryId)
    {
        var data = await _mediator.Send(new GetInventoryValuationReportQuery { WarehouseId = warehouseId, CategoryId = categoryId });

        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("تقييم المخزون");
        worksheet.RightToLeft = true;

        worksheet.Cell(1, 1).Value = "كود الصنف";
        worksheet.Cell(1, 2).Value = "اسم الصنف";
        worksheet.Cell(1, 3).Value = "الفئة";
        worksheet.Cell(1, 4).Value = "المستودع";
        worksheet.Cell(1, 5).Value = "الوحدة الأساسية";
        worksheet.Cell(1, 6).Value = "الكمية";
        worksheet.Cell(1, 7).Value = "متوسط التكلفة";
        worksheet.Cell(1, 8).Value = "إجمالي القيمة";

        var headerRange = worksheet.Range("A1:H1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#1F497D");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        int row = 2;
        foreach (var item in data)
        {
            worksheet.Cell(row, 1).Value = item.ItemCode;
            worksheet.Cell(row, 2).Value = item.ItemName;
            worksheet.Cell(row, 3).Value = item.CategoryName;
            worksheet.Cell(row, 4).Value = item.WarehouseName;
            worksheet.Cell(row, 5).Value = item.UOMName;
            worksheet.Cell(row, 6).Value = item.Quantity;
            worksheet.Cell(row, 7).Value = item.AverageCost;
            worksheet.Cell(row, 8).Value = item.TotalValuation;
            row++;
        }

        worksheet.Columns().AdjustToContents(1, 50);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "InventoryValuationReport.xlsx");
    }
}
