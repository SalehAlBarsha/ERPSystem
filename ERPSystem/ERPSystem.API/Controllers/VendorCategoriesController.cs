using ERPSystem.Application.Accounting.VendorCategories.Queries;
using ERPSystem.Application.Accounting.VendorCategories.Commands;
using ERPSystem.Application.Accounting.VendorCategories.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class VendorCategoriesController : ControllerBase
{
    private readonly IMediator _mediator;

    public VendorCategoriesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<VendorCategoryDto>>> GetCategories()
    {
        // Admin gets all categories
        string? userId = (User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام") || User.Identity?.Name == "admin") 
            ? null 
            : User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        var query = new GetVendorCategoriesQuery { UserId = userId };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "Vendors.Create")]
    public async Task<ActionResult<int>> CreateCategory([FromBody] CreateVendorCategoryCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Vendors.Create")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] UpdateVendorCategoryCommand command)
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
    [Authorize(Policy = "Vendors.Create")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteVendorCategoryCommand { Id = id });
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
