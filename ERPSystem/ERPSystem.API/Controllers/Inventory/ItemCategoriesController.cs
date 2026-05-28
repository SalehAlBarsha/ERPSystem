using ERPSystem.Application.Inventory.ItemCategories.Commands;
using ERPSystem.Application.Inventory.ItemCategories.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Inventory;

[ApiController]
[Route("api/inventory/item-categories")]
[Authorize]
public class ItemCategoriesController : ControllerBase
{
    private readonly IMediator _mediator;
    public ItemCategoriesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "ItemCategories.View")]
    public async Task<IActionResult> Get()
        => Ok(await _mediator.Send(new GetItemCategoriesQuery()));

    [HttpPost]
    [Authorize(Policy = "ItemCategories.Create")]
    public async Task<IActionResult> Create([FromBody] CreateItemCategoryCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "ItemCategories.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemCategoryCommand command)
    {
        try { command.Id = id; await _mediator.Send(command); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "ItemCategories.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try { await _mediator.Send(new DeleteItemCategoryCommand { Id = id }); return Ok(new { Success = true }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
