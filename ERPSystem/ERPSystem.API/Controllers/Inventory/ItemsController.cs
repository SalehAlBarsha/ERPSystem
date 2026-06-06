using ERPSystem.Application.Inventory.Items.Commands;
using ERPSystem.Application.Inventory.Items.Queries;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/items")]
[Authorize]
public class ItemsController : ControllerBase
{
    private readonly IMediator _mediator;
    public ItemsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "Items.View")]
    public async Task<IActionResult> Get(
        [FromQuery] int? categoryId, 
        [FromQuery] ItemType? itemType, 
        [FromQuery] bool? isActive, 
        [FromQuery] string? search,
        [FromQuery] int? warehouseId,
        [FromQuery] bool? onlyWithBalance,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortLabel = null,
        [FromQuery] string? sortDirection = null)
        => Ok(await _mediator.Send(new GetItemsPagedQuery 
        { 
            CategoryId = categoryId, 
            ItemType = itemType, 
            IsActive = isActive, 
            Search = search,
            WarehouseId = warehouseId,
            OnlyWithBalance = onlyWithBalance,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SortLabel = sortLabel,
            SortDirection = sortDirection
        }));

    [HttpGet("{id}")]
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

    [HttpPut("{id}")]
    [Authorize(Policy = "Items.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "Items.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await _mediator.Send(new DeleteItemCommand { Id = id }); return Ok(new { Success = true }); }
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
}
