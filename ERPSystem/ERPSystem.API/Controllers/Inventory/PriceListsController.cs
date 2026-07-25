using ERPSystem.Application.Inventory.PriceLists.Commands;
using ERPSystem.Application.Inventory.PriceLists.Queries;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/price-lists")]
[Authorize]
public class PriceListsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PriceListsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "PriceLists.View")]
    public async Task<ActionResult<List<PriceListDto>>> GetAll([FromQuery] bool onlyActive = true)
    {
        return Ok(await _mediator.Send(new GetPriceListsQuery { OnlyActive = onlyActive }));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "PriceLists.View")]
    public async Task<ActionResult<PriceListDto>> GetById(int id)
    {
        var result = await _mediator.Send(new GetPriceListByIdQuery { Id = id });
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "PriceLists.Manage")]
    public async Task<ActionResult<int>> Create([FromBody] CreatePriceListCommand command)
    {
        try
        {
            var id = await _mediator.Send(command);
            return Ok(new { Id = id });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "PriceLists.Manage")]
    public async Task<ActionResult<bool>> Update(int id, [FromBody] UpdatePriceListCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/items")]
    [Authorize(Policy = "PriceLists.Manage")]
    public async Task<ActionResult<bool>> SetItems(int id, [FromBody] List<PriceListItemDto> items)
    {
        try
        {
            var command = new SetPriceListItemsCommand { PriceListId = id, Items = items };
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "PriceLists.Manage")]
    public async Task<ActionResult<bool>> Delete(int id)
    {
        try
        {
            var result = await _mediator.Send(new DeletePriceListCommand { Id = id });
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/upload-excel")]
    [Authorize(Policy = "PriceLists.Manage")]
    public async Task<ActionResult<bool>> UploadExcel(int id, IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { Error = "لم يتم تحديد ملف أو الملف فارغ." });

        try
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            var command = new UploadPriceListExcelCommand { PriceListId = id, ExcelData = stream.ToArray() };
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/upload-components-excel")]
    [Authorize(Policy = "PriceLists.Manage")]
    public async Task<IActionResult> UploadComponentsExcel(int id, IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { Error = "يرجى اختيار ملف اكسل صالح." });

        try
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var command = new UploadPriceListItemComponentsExcelCommand 
            { 
                PriceListId = id, 
                ExcelData = ms.ToArray() 
            };
            var success = await _mediator.Send(command);
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("{priceListId}/items/{itemId}/components")]
    [Authorize(Policy = "PriceLists.View")]
    public async Task<IActionResult> GetItemComponents(int priceListId, int itemId)
    {
        try
        {
            var query = new GetPriceListItemComponentsQuery { PriceListId = priceListId, ItemId = itemId };
            return Ok(await _mediator.Send(query));
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{priceListId}/items/{itemId}/components")]
    [Authorize(Policy = "PriceLists.Manage")]
    public async Task<IActionResult> SaveItemComponents(int priceListId, int itemId, [FromBody] List<PriceListItemComponentInputDto> components)
    {
        try
        {
            var command = new SavePriceListItemComponentsCommand 
            { 
                PriceListId = priceListId, 
                ItemId = itemId, 
                Components = components 
            };
            return Ok(await _mediator.Send(command));
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
