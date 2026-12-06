using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.Accounting.CustomerCategories.Queries;
using ERPSystem.Application.Accounting.CustomerCategories.Commands;
using ERPSystem.Application.Accounting.CustomerCategories.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CustomerCategoriesController : ControllerBase
{
    private readonly IMediator _mediator;

    public CustomerCategoriesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<List<CustomerCategoryDto>>> GetCategories()
    {
        string? userId = User.IsSystemAdmin()
            ? null
            : User.GetUserIdString();

        var query = new GetCustomerCategoriesQuery { UserId = userId };
        var result = await _mediator.Send(query);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "Customers.Create")]
    public async Task<ActionResult<int>> CreateCategory([FromBody] CreateCustomerCategoryCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "Customers.Edit")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] UpdateCustomerCategoryCommand command)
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
    [Authorize(Policy = "Customers.Delete")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteCustomerCategoryCommand { Id = id });
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
