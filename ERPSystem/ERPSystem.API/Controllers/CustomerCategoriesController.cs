using ERPSystem.Application.Accounting.CustomerCategories.Queries;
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
        // Admin gets all categories
        string? userId = (User.IsInRole("Admin") || User.IsInRole("System Admin") || User.IsInRole("مدير النظام") || User.Identity?.Name == "admin") 
            ? null 
            : User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        var query = new GetCustomerCategoriesQuery { UserId = userId };
        var result = await _mediator.Send(query);
        return Ok(result);
    }
}
