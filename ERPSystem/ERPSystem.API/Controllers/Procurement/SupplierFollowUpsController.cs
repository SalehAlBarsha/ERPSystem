using ERPSystem.Application.Procurement.FollowUps.Commands;
using ERPSystem.Application.Procurement.FollowUps.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SupplierFollowUpsController : ControllerBase
{
    private readonly IMediator _mediator;
    public SupplierFollowUpsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "SupplierFollowUps.View")]
    public async Task<IActionResult> Get()
    {
        return Ok(await _mediator.Send(new GetSupplierFollowUpsQuery()));
    }

    [HttpPost]
    [Authorize(Policy = "SupplierFollowUps.Create")]
    public async Task<IActionResult> Create([FromBody] CreateSupplierFollowUpCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
