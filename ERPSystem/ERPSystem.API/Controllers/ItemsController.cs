using ERPSystem.Application.Inventory.Items.Commands;
using ERPSystem.Application.Inventory.Items.Queries;
using ERPSystem.Application.Inventory.Items.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ItemsController : ControllerBase
{
    private readonly IMediator _mediator;
    public ItemsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> Get([FromQuery] int? categoryId, [FromQuery] string? search)
    {
        var query = new GetItemsQuery { CategoryId = categoryId, Search = search };
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> GetById(int id)
    {
        var query = new GetItemByIdQuery { Id = id };
        var result = await _mediator.Send(query);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "Items.Create")]
    public async Task<IActionResult> Create([FromBody] CreateItemCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Items.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var cmd = new DeleteItemCommand { Id = id };
            var success = await _mediator.Send(cmd);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("parse-excel-lines")]
    [Authorize]
    public async Task<IActionResult> ParseExcelLines(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الملف فارغ أو غير صالح.");

        try
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            stream.Position = 0;

            using var workbook = new ClosedXML.Excel.XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet == null)
                return BadRequest("لا توجد أوراق عمل في ملف الإكسيل.");

            var rows = worksheet.RangeUsed().RowsUsed().Skip(1); // Skip header row
            var parsedLines = new System.Collections.Generic.List<ParsedLineDto>();
            
            var items = await _mediator.Send(new GetItemsQuery());
            var itemLookup = items.ToDictionary(i => i.ItemCode.Trim().ToLower(), i => i);

            int rowNumber = 1;
            foreach (var row in rows)
            {
                rowNumber++;
                var codeCell = row.Cell(1).GetString().Trim();
                if (string.IsNullOrEmpty(codeCell)) continue;

                var qtyStr = row.Cell(2).GetString().Trim();
                var priceStr = row.Cell(3).GetString().Trim();
                var notesCell = row.Cell(4).GetString().Trim();

                decimal qty = 1;
                decimal.TryParse(qtyStr, out qty);
                if (qty <= 0) qty = 1;

                decimal price = 0;
                decimal.TryParse(priceStr, out price);

                if (itemLookup.TryGetValue(codeCell.ToLower(), out var matchedItem))
                {
                    parsedLines.Add(new ParsedLineDto
                    {
                        ItemId = matchedItem.Id,
                        ItemCode = matchedItem.ItemCode,
                        ItemName = matchedItem.NameAr,
                        Quantity = qty,
                        UnitPrice = price,
                        Notes = notesCell
                    });
                }
                else
                {
                    parsedLines.Add(new ParsedLineDto
                    {
                        ItemId = 0,
                        ItemCode = codeCell,
                        ItemName = "صنف غير معروف",
                        Quantity = qty,
                        UnitPrice = price,
                        Notes = notesCell
                    });
                }
            }

            return Ok(parsedLines);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("parse-serial-excel")]
    [Authorize]
    public async Task<IActionResult> ParseSerialExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الملف فارغ أو غير صالح.");

        try
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            stream.Position = 0;

            using var workbook = new ClosedXML.Excel.XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet == null)
                return BadRequest("لا توجد أوراق عمل في ملف الإكسيل.");

            var rows = worksheet.RangeUsed().RowsUsed();
            var serials = new System.Collections.Generic.List<string>();

            foreach (var row in rows)
            {
                var val = row.Cell(1).GetString().Trim();
                if (!string.IsNullOrEmpty(val))
                {
                    serials.Add(val);
                }
            }

            return Ok(serials);
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("{id}/available-serials")]
    [Authorize]
    public async Task<IActionResult> GetAvailableSerials(int id, [FromQuery] int warehouseId)
    {
        return Ok(await _mediator.Send(new GetAvailableSerialsQuery { ItemId = id, WarehouseId = warehouseId }));
    }

    [HttpGet("batches")]
    [Authorize]
    public async Task<IActionResult> GetBatches([FromQuery] int? warehouseId, [FromQuery] int? itemId)
    {
        return Ok(await _mediator.Send(new GetItemBatchesQuery { WarehouseId = warehouseId, ItemId = itemId }));
    }

    [HttpGet("serials")]
    [Authorize]
    public async Task<IActionResult> GetSerials([FromQuery] int? warehouseId, [FromQuery] int? itemId, [FromQuery] string? search)
    {
        return Ok(await _mediator.Send(new GetItemSerialsQuery { WarehouseId = warehouseId, ItemId = itemId, Search = search }));
    }

    [HttpPost("parse-excel")]
    [Authorize(Policy = "Items.Create")]
    public async Task<IActionResult> ParseExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الرجاء اختيار ملف صالح.");

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest("يجب أن يكون الملف بصيغة إكسيل (.xlsx).");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);

        var command = new ParseItemsExcelCommand
        {
            FileName = file.FileName,
            FileContent = ms.ToArray()
        };

        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("import-bulk")]
    [Authorize(Policy = "Items.Create")]
    public async Task<IActionResult> ImportBulk([FromBody] System.Collections.Generic.List<ParsedItemDto> items)
    {
        if (items == null || !items.Any())
            return BadRequest("قائمة الأصناف فارغة.");

        var command = new ImportItemsBulkCommand { Items = items };
        var result = await _mediator.Send(command);
        
        if (!result.Success)
            return BadRequest(result);

        return Ok(result);
    }

    [HttpPut("batches/{id}/toggle-freeze")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> ToggleBatchFreeze(int id)
    {
        try
        {
            var isFrozen = await _mediator.Send(new ToggleBatchFreezeCommand { BatchId = id });
            return Ok(new { IsFrozen = isFrozen });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("serials/{id}/warranty")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> UpdateSerialWarranty(int id, [FromBody] UpdateSerialWarrantyDto dto)
    {
        try
        {
            var success = await _mediator.Send(new UpdateSerialWarrantyCommand { SerialId = id, WarrantyExpirationDate = dto.WarrantyExpirationDate });
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}

public class UpdateSerialWarrantyDto
{
    public DateTime? WarrantyExpirationDate { get; set; }
}


