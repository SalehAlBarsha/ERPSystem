using ERPSystem.Application.Accounting.FixedAssets;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FixedAssetsController : ControllerBase
{
    private readonly IMediator _mediator;
    public FixedAssetsController(IMediator mediator) => _mediator = mediator;

    [HttpGet("categories")]
    [Authorize(Policy = "Accounts.View")]
    public async Task<IActionResult> GetCategories() => Ok(await _mediator.Send(new GetFixedAssetCategoriesQuery()));

    [HttpPost("categories")]
    [Authorize(Policy = "Accounts.Edit")]
    public async Task<IActionResult> CreateCategory([FromBody] CreateFixedAssetCategoryCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpGet]
    [Authorize(Policy = "Accounts.View")]
    public async Task<IActionResult> GetAssets([FromQuery] int? categoryId = null, [FromQuery] AssetStatus? status = null)
        => Ok(await _mediator.Send(new GetFixedAssetsQuery { CategoryId = categoryId, Status = status }));

    [HttpPost]
    [Authorize(Policy = "Accounts.Edit")]
    public async Task<IActionResult> CreateAsset([FromBody] CreateFixedAssetCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("depreciate")]
    [Authorize(Policy = "JournalEntries.Post")]
    public async Task<IActionResult> RunDepreciation([FromBody] RunMonthlyDepreciationCommand command)
    {
        try { return Ok(await _mediator.Send(command)); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("{id}/dispose")]
    [Authorize(Policy = "JournalEntries.Post")]
    public async Task<IActionResult> Dispose(int id, [FromBody] DisposeFixedAssetCommand command)
    {
        try
        {
            command.FixedAssetId = id;
            var jeId = await _mediator.Send(command);
            return Ok(new { JournalEntryId = jeId });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
