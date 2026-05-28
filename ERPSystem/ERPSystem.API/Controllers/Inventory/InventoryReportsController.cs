using ERPSystem.Application.Inventory.Reports.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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
    public async Task<IActionResult> ItemMovement([FromQuery] int itemId, [FromQuery] int? warehouseId, [FromQuery] DateTime fromDate, [FromQuery] DateTime toDate)
        => Ok(await _mediator.Send(new GetItemMovementReportQuery { ItemId = itemId, WarehouseId = warehouseId, FromDate = fromDate, ToDate = toDate }));

    [HttpGet("reorder-point")]
    public async Task<IActionResult> ReorderPoint()
        => Ok(await _mediator.Send(new GetReorderPointReportQuery()));

    [HttpGet("slow-moving")]
    public async Task<IActionResult> SlowMoving([FromQuery] int daysThreshold = 90)
        => Ok(await _mediator.Send(new GetSlowMovingItemsReportQuery { DaysThreshold = daysThreshold }));
}
