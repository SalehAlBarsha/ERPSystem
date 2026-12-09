using ERPSystem.Application.Inventory.Items.Commands;
using ERPSystem.Application.Inventory.Items.DTOs;
using ERPSystem.Application.Inventory.Items.Queries;
using ERPSystem.Application.Inventory.ItemCategories.Queries;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/items")]
[Route("api/items")]
[Authorize]
public class ItemsController : ControllerBase
{
    private readonly IMediator _mediator;
    public ItemsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Get(
        [FromQuery] int? categoryId, 
        [FromQuery] ItemType? itemType, 
        [FromQuery] bool? isActive, 
        [FromQuery] string? search,
        [FromQuery] int? warehouseId,
        [FromQuery] bool? onlyWithBalance,
        [FromQuery] int? pageNumber = null,
        [FromQuery] int? pageSize = null,
        [FromQuery] string? sortLabel = null,
        [FromQuery] string? sortDirection = null)
    {
        // When pageSize is not specified (e.g., flat list requested via api/items or api/Items)
        if (!pageSize.HasValue)
        {
            return Ok(await _mediator.Send(new GetItemsQuery 
            { 
                CategoryId = categoryId, 
                ItemType = itemType,
                IsActive = isActive,
                Search = search 
            }));
        }

        int page = pageNumber ?? 0;
        int size = pageSize.Value;
        if (size < 1) size = 10;
        if (size > 200) size = 200;
        if (page < 0) page = 0;

        return Ok(await _mediator.Send(new GetItemsPagedQuery 
        { 
            CategoryId = categoryId, 
            ItemType = itemType, 
            IsActive = isActive, 
            Search = search,
            WarehouseId = warehouseId,
            OnlyWithBalance = onlyWithBalance,
            PageNumber = page,
            PageSize = size,
            SortLabel = sortLabel,
            SortDirection = sortDirection
        }));
    }

    [HttpGet("all")]
    [Authorize]
    public async Task<IActionResult> GetAll([FromQuery] int? categoryId, [FromQuery] string? search)
        => Ok(await _mediator.Send(new GetItemsQuery { CategoryId = categoryId, Search = search }));

    [HttpGet("{id:int}")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetItemByIdQuery { Id = id });
        return result != null ? Ok(result) : NotFound();
    }

    [HttpPost]
    [Authorize(Policy = "Items.Create")]
    public async Task<IActionResult> Create([FromBody] CreateItemCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Items.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteItemCommand { Id = id });
            if (!success) return NotFound();
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("bulk-archive")]
    [Authorize(Policy = "Items.Delete")]
    public async Task<IActionResult> BulkArchive([FromBody] BulkArchiveItemsCommand command)
    {
        try { return Ok(new { Success = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("bulk-restore")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> BulkRestore([FromBody] BulkRestoreItemsCommand command)
    {
        try { return Ok(new { Success = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("bulk-update")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> BulkUpdate([FromBody] BulkUpdateItemsCommand command)
    {
        try { return Ok(new { Success = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("parse-excel-lines")]
    [Authorize(Policy = "Items.View")]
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

            var range = worksheet.RangeUsed();
            if (range == null)
                return BadRequest("ملف الإكسيل فارغ.");

            var firstRow = range.FirstRow();
            int codeCol = 1;
            int qtyCol = 2;
            int costCol = -1;
            int notesCol = -1;

            for (int c = 1; c <= firstRow.CellCount(); c++)
            {
                var h = firstRow.Cell(c).GetString().Trim().ToLower();
                if (h.Contains("رمز") || h.Contains("كود") || h.Contains("code")) codeCol = c;
                else if (h.Contains("كمية") || h.Contains("qty") || h.Contains("quantity")) qtyCol = c;
                else if (h.Contains("سعر") || h.Contains("تكل") || h.Contains("cost") || h.Contains("price")) costCol = c;
                else if (h.Contains("ملاحظ") || h.Contains("note")) notesCol = c;
            }

            // If header detection didn't match price or notes, fallback to standard column layout
            if (costCol == -1 && notesCol == -1)
            {
                if (firstRow.CellCount() >= 4)
                {
                    costCol = 3;
                    notesCol = 4;
                }
                else if (firstRow.CellCount() == 3)
                {
                    notesCol = 3;
                }
            }

            var rows = range.RowsUsed().Skip(1); // Skip header row
            var parsedLines = new List<ParsedLineDto>();
            
            var items = await _mediator.Send(new GetItemsQuery());
            var itemLookup = items.ToDictionary(i => i.ItemCode.Trim().ToLower(), i => i);

            foreach (var row in rows)
            {
                var codeCell = row.Cell(codeCol).GetString().Trim();
                if (string.IsNullOrEmpty(codeCell)) continue;

                var qtyStr = row.Cell(qtyCol).GetString().Trim();
                var priceStr = costCol > 0 ? row.Cell(costCol).GetString().Trim() : "0";
                var notesCell = notesCol > 0 ? row.Cell(notesCol).GetString().Trim() : "";

                decimal qty = 1;
                decimal.TryParse(qtyStr, out qty);
                if (qty <= 0) qty = 1;

                decimal price = 0;
                if (!string.IsNullOrEmpty(priceStr))
                {
                    decimal.TryParse(priceStr, out price);
                }

                if (itemLookup.TryGetValue(codeCell.ToLower(), out var matchedItem))
                {
                    parsedLines.Add(new ParsedLineDto
                    {
                        ItemId = matchedItem.Id,
                        ItemCode = matchedItem.ItemCode,
                        ItemName = matchedItem.NameAr,
                        Quantity = qty,
                        UnitPrice = price,
                        Notes = notesCell,
                        IsBatchTracked = matchedItem.IsBatchTracked,
                        IsSerialTracked = matchedItem.IsSerialTracked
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
                        Notes = notesCell,
                        IsBatchTracked = false,
                        IsSerialTracked = false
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
    [Authorize(Policy = "Items.View")]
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

            var range = worksheet.RangeUsed();
            if (range == null)
                return BadRequest("ملف الإكسيل فارغ.");

            var rows = range.RowsUsed().Skip(1);
            var serials = new List<string>();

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

    [HttpGet("{id:int}/available-serials")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> GetAvailableSerials(int id, [FromQuery] int warehouseId)
    {
        return Ok(await _mediator.Send(new GetAvailableSerialsQuery { ItemId = id, WarehouseId = warehouseId }));
    }

    [HttpGet("batches")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> GetBatches([FromQuery] int? warehouseId, [FromQuery] int? itemId)
    {
        return Ok(await _mediator.Send(new GetItemBatchesQuery { WarehouseId = warehouseId, ItemId = itemId }));
    }

    [HttpGet("serials")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> GetSerials(
        [FromQuery] int? warehouseId, 
        [FromQuery] int? itemId, 
        [FromQuery] ItemSerialStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortLabel = null,
        [FromQuery] string? sortDirection = null)
    {
        if (pageSize < 1) pageSize = 10;
        if (pageSize > 200) pageSize = 200;
        if (pageNumber < 0) pageNumber = 0;

        return Ok(await _mediator.Send(new GetItemSerialsQuery 
        { 
            WarehouseId = warehouseId, 
            ItemId = itemId, 
            Status = status,
            Search = search,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SortLabel = sortLabel,
            SortDirection = sortDirection
        }));
    }

    [HttpPost("parse-excel")]
    [Authorize(Policy = "Items.Create")]
    public async Task<IActionResult> ParseExcel(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("الرجاء اختيار ملف صالح.");

        if (file.Length > 20 * 1024 * 1024)
            return BadRequest("حجم الملف يتجاوز الحد المسموح (20 ميجابايت).");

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
    public async Task<IActionResult> ImportBulk([FromBody] List<ParsedItemDto> items)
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
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("download-template")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> DownloadTemplate()
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("الأصناف");

        // Write headers
        worksheet.Cell(1, 1).Value = "كود الصنف";
        worksheet.Cell(1, 2).Value = "الاسم العربي";
        worksheet.Cell(1, 3).Value = "الاسم الانجليزي";
        worksheet.Cell(1, 4).Value = "الوصف";
        worksheet.Cell(1, 5).Value = "الباركود";
        worksheet.Cell(1, 6).Value = "النوع";
        worksheet.Cell(1, 7).Value = "القسم";
        worksheet.Cell(1, 8).Value = "وحدة القياس الأساسية";
        worksheet.Cell(1, 9).Value = "وحدة القياس الثانوية";
        worksheet.Cell(1, 10).Value = "معامل التحويل";
        worksheet.Cell(1, 11).Value = "حد الطلب";
        worksheet.Cell(1, 12).Value = "كمية الطلب";
        worksheet.Cell(1, 13).Value = "الحد الأقصى للمخزون";
        worksheet.Cell(1, 14).Value = "تتبع المخزون";
        worksheet.Cell(1, 15).Value = "تتبع الدفعات";
        worksheet.Cell(1, 16).Value = "تتبع السيريال";

        // Style headers
        var headerRange = worksheet.Range("A1:P1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        // Sample row
        worksheet.Cell(2, 1).Value = "ITM-001";
        worksheet.Cell(2, 2).Value = "صنف تجريبي 1";
        worksheet.Cell(2, 3).Value = "Test Item 1";
        worksheet.Cell(2, 4).Value = "وصف الصنف التجريبي";
        worksheet.Cell(2, 5).Value = "123456789";
        worksheet.Cell(2, 6).Value = "منتجات تامة";
        worksheet.Cell(2, 7).Value = "عام";
        worksheet.Cell(2, 8).Value = "PCS";
        worksheet.Cell(2, 9).Value = "";
        worksheet.Cell(2, 10).Value = 1;
        worksheet.Cell(2, 11).Value = 5;
        worksheet.Cell(2, 12).Value = 10;
        worksheet.Cell(2, 13).Value = 100;
        worksheet.Cell(2, 14).Value = "نعم";
        worksheet.Cell(2, 15).Value = "لا";
        worksheet.Cell(2, 16).Value = "لا";

        // Create Lookups sheet for Dropdown values
        var lookupSheet = workbook.Worksheets.Add("Lookups");
        
        // Col A: Types
        lookupSheet.Cell(1, 1).Value = "الأنواع";
        lookupSheet.Cell(2, 1).Value = "منتجات تامة";
        lookupSheet.Cell(3, 1).Value = "مواد خام";
        lookupSheet.Cell(4, 1).Value = "قطع غيار";
        lookupSheet.Cell(5, 1).Value = "مستلزمات مكتبية";
        lookupSheet.Cell(6, 1).Value = "خدمات";

        // Col B: Yes/No
        lookupSheet.Cell(1, 2).Value = "نعم/لا";
        lookupSheet.Cell(2, 2).Value = "نعم";
        lookupSheet.Cell(3, 2).Value = "لا";

        // Col C: Categories
        lookupSheet.Cell(1, 3).Value = "الأقسام";
        var categories = await _mediator.Send(new GetItemCategoriesQuery());
        int catIndex = 2;

        void AddCategoryRecursive(ERPSystem.Application.Inventory.ItemCategories.DTOs.ItemCategoryDto c)
        {
            lookupSheet.Cell(catIndex++, 3).Value = c.NameAr;
            if (c.SubCategories != null)
            {
                foreach (var sub in c.SubCategories)
                {
                    AddCategoryRecursive(sub);
                }
            }
        }

        foreach (var cat in categories)
        {
            AddCategoryRecursive(cat);
        }

        // Col D: UOMs
        lookupSheet.Cell(1, 4).Value = "الوحدات";
        var uoms = await _mediator.Send(new ERPSystem.Application.Inventory.UnitsOfMeasure.Queries.GetUnitsOfMeasureQuery());
        int uomIndex = 2;
        foreach (var u in uoms)
        {
            lookupSheet.Cell(uomIndex++, 4).Value = u.Code;
        }

        // Hide lookupSheet
        lookupSheet.Visibility = ClosedXML.Excel.XLWorksheetVisibility.Hidden;

        // Apply validations to sheet 1
        for (int r = 2; r <= 100; r++)
        {
            worksheet.Cell(r, 6).CreateDataValidation().List("Lookups!$A$2:$A$6", true);
            worksheet.Cell(r, 14).CreateDataValidation().List("Lookups!$B$2:$B$3", true);
            worksheet.Cell(r, 15).CreateDataValidation().List("Lookups!$B$2:$B$3", true);
            worksheet.Cell(r, 16).CreateDataValidation().List("Lookups!$B$2:$B$3", true);
            
            if (catIndex > 2)
            {
                worksheet.Cell(r, 7).CreateDataValidation().List($"Lookups!$C$2:$C${catIndex - 1}", true);
            }
            if (uomIndex > 2)
            {
                worksheet.Cell(r, 8).CreateDataValidation().List($"Lookups!$D$2:$D${uomIndex - 1}", true);
                worksheet.Cell(r, 9).CreateDataValidation().List($"Lookups!$D$2:$D${uomIndex - 1}", true);
            }
        }

        worksheet.Columns().AdjustToContents(1, 50);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var content = stream.ToArray();

        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ItemsTemplate.xlsx");
    }

    [HttpGet("export-excel")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> ExportExcel([FromQuery] int? categoryId, [FromQuery] string? search)
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("الأصناف");

        // Write headers
        worksheet.Cell(1, 1).Value = "كود الصنف";
        worksheet.Cell(1, 2).Value = "الاسم العربي";
        worksheet.Cell(1, 3).Value = "الاسم الانجليزي";
        worksheet.Cell(1, 4).Value = "الوصف";
        worksheet.Cell(1, 5).Value = "الباركود";
        worksheet.Cell(1, 6).Value = "النوع";
        worksheet.Cell(1, 7).Value = "القسم";
        worksheet.Cell(1, 8).Value = "وحدة القياس الأساسية";
        worksheet.Cell(1, 9).Value = "وحدة القياس الثانوية";
        worksheet.Cell(1, 10).Value = "معامل التحويل";
        worksheet.Cell(1, 11).Value = "حد الطلب";
        worksheet.Cell(1, 12).Value = "كمية الطلب";
        worksheet.Cell(1, 13).Value = "الحد الأقصى للمخزون";
        worksheet.Cell(1, 14).Value = "تتبع المخزون";
        worksheet.Cell(1, 15).Value = "تتبع الدفعات";
        worksheet.Cell(1, 16).Value = "تتبع السيريال";

        // Style headers
        var headerRange = worksheet.Range("A1:P1");
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        // Fetch all items from DB
        var items = await _mediator.Send(new GetItemsQuery { CategoryId = categoryId, Search = search });
        int rIndex = 2;
        foreach (var item in items)
        {
            worksheet.Cell(rIndex, 1).Value = item.ItemCode;
            worksheet.Cell(rIndex, 2).Value = item.NameAr;
            worksheet.Cell(rIndex, 3).Value = item.NameEn;
            worksheet.Cell(rIndex, 4).Value = item.Description ?? "";
            worksheet.Cell(rIndex, 5).Value = item.Barcode ?? "";
            worksheet.Cell(rIndex, 6).Value = item.ItemTypeName;
            worksheet.Cell(rIndex, 7).Value = item.CategoryName ?? "";
            worksheet.Cell(rIndex, 8).Value = item.PrimaryUOMCode;
            worksheet.Cell(rIndex, 9).Value = item.SecondaryUOMCode ?? "";
            worksheet.Cell(rIndex, 10).Value = item.ConversionFactor;
            worksheet.Cell(rIndex, 11).Value = item.ReorderPoint;
            worksheet.Cell(rIndex, 12).Value = item.ReorderQuantity;
            worksheet.Cell(rIndex, 13).Value = item.MaxStock;
            worksheet.Cell(rIndex, 14).Value = item.TrackInventory ? "نعم" : "لا";
            worksheet.Cell(rIndex, 15).Value = item.IsBatchTracked ? "نعم" : "لا";
            worksheet.Cell(rIndex, 16).Value = item.IsSerialTracked ? "نعم" : "لا";
            rIndex++;
        }

        // Create Lookups sheet for Dropdown values
        var lookupSheet = workbook.Worksheets.Add("Lookups");
        
        // Col A: Types
        lookupSheet.Cell(1, 1).Value = "الأنواع";
        lookupSheet.Cell(2, 1).Value = "منتجات تامة";
        lookupSheet.Cell(3, 1).Value = "مواد خام";
        lookupSheet.Cell(4, 1).Value = "قطع غيار";
        lookupSheet.Cell(5, 1).Value = "مستلزمات مكتبية";
        lookupSheet.Cell(6, 1).Value = "خدمات";

        // Col B: Yes/No
        lookupSheet.Cell(1, 2).Value = "نعم/لا";
        lookupSheet.Cell(2, 2).Value = "نعم";
        lookupSheet.Cell(3, 2).Value = "لا";

        // Col C: Categories (Recursive)
        lookupSheet.Cell(1, 3).Value = "الأقسام";
        var categories = await _mediator.Send(new GetItemCategoriesQuery());
        int catIndex = 2;

        void AddCategoryRecursive(ERPSystem.Application.Inventory.ItemCategories.DTOs.ItemCategoryDto c)
        {
            lookupSheet.Cell(catIndex++, 3).Value = c.NameAr;
            if (c.SubCategories != null)
            {
                foreach (var sub in c.SubCategories)
                {
                    AddCategoryRecursive(sub);
                }
            }
        }

        foreach (var cat in categories)
        {
            AddCategoryRecursive(cat);
        }

        // Col D: UOMs
        lookupSheet.Cell(1, 4).Value = "الوحدات";
        var uoms = await _mediator.Send(new ERPSystem.Application.Inventory.UnitsOfMeasure.Queries.GetUnitsOfMeasureQuery());
        int uomIndex = 2;
        foreach (var u in uoms)
        {
            lookupSheet.Cell(uomIndex++, 4).Value = u.Code;
        }

        // Hide lookupSheet
        lookupSheet.Visibility = ClosedXML.Excel.XLWorksheetVisibility.Hidden;

        // Apply validations to sheet 1
        int maxRows = Math.Max(200, rIndex + 100);
        for (int r = 2; r <= maxRows; r++)
        {
            worksheet.Cell(r, 6).CreateDataValidation().List("Lookups!$A$2:$A$6", true);
            worksheet.Cell(r, 14).CreateDataValidation().List("Lookups!$B$2:$B$3", true);
            worksheet.Cell(r, 15).CreateDataValidation().List("Lookups!$B$2:$B$3", true);
            worksheet.Cell(r, 16).CreateDataValidation().List("Lookups!$B$2:$B$3", true);
            
            if (catIndex > 2)
            {
                worksheet.Cell(r, 7).CreateDataValidation().List($"Lookups!$C$2:$C${catIndex - 1}", true);
            }
            if (uomIndex > 2)
            {
                worksheet.Cell(r, 8).CreateDataValidation().List($"Lookups!$D$2:$D${uomIndex - 1}", true);
                worksheet.Cell(r, 9).CreateDataValidation().List($"Lookups!$D$2:$D${uomIndex - 1}", true);
            }
        }

        worksheet.Columns().AdjustToContents(1, 50);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var content = stream.ToArray();

        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ExportedItems.xlsx");
    }

    [HttpGet("download-lines-template")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> DownloadLinesTemplate([FromQuery] bool includeCost = true)
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook();
        var worksheet = workbook.Worksheets.Add("بنود الحركة");

        // Write headers
        worksheet.Cell(1, 1).Value = "رمز الصنف";
        worksheet.Cell(1, 2).Value = "الكمية";
        int lastCol = 3;
        if (includeCost)
        {
            worksheet.Cell(1, 3).Value = "السعر/التكلفة";
            worksheet.Cell(1, 4).Value = "الملاحظات";
            lastCol = 4;
        }
        else
        {
            worksheet.Cell(1, 3).Value = "الملاحظات";
        }

        // Style headers
        var headerRange = worksheet.Range(1, 1, 1, lastCol);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#4F81BD");
        headerRange.Style.Font.FontColor = ClosedXML.Excel.XLColor.White;

        // Sample row
        worksheet.Cell(2, 1).Value = "ITM-001";
        worksheet.Cell(2, 2).Value = 10;
        if (includeCost)
        {
            worksheet.Cell(2, 3).Value = 15.5;
            worksheet.Cell(2, 4).Value = "ملاحظة تجريبية";
        }
        else
        {
            worksheet.Cell(2, 3).Value = "ملاحظة تجريبية";
        }

        // Create Lookups sheet for Dropdown values
        var lookupSheet = workbook.Worksheets.Add("Lookups");
        lookupSheet.Cell(1, 1).Value = "أكواد الأصناف";
        
        var items = await _mediator.Send(new GetItemsQuery());
        int index = 2;
        foreach (var item in items)
        {
            lookupSheet.Cell(index++, 1).Value = item.ItemCode;
        }

        // Hide lookupSheet
        lookupSheet.Visibility = ClosedXML.Excel.XLWorksheetVisibility.Hidden;

        // Apply validation
        for (int r = 2; r <= 100; r++)
        {
            if (index > 2)
            {
                worksheet.Cell(r, 1).CreateDataValidation().List($"Lookups!$A$2:$A${index - 1}", true);
            }
        }

        worksheet.Columns().AdjustToContents(1, 50);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var content = stream.ToArray();

        return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "TransactionLinesTemplate.xlsx");
    }

    [HttpGet("{id:int}/components")]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> GetComponents(int id)
    {
        return Ok(await _mediator.Send(new GetItemComponentsQuery { ParentItemId = id }));
    }

    [HttpPost("{id:int}/components")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> SaveComponents(int id, [FromBody] List<ItemComponentInputDto> components)
    {
        var command = new SaveItemComponentsCommand { ParentItemId = id, Components = components };
        return Ok(await _mediator.Send(command));
    }
}
