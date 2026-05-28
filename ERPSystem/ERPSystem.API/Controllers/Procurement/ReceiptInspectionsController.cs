using ERPSystem.Application.Procurement.ReceiptInspections.Commands;
using ERPSystem.Application.Procurement.ReceiptInspections.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ReceiptInspectionsController : ControllerBase
{
    private readonly IMediator _mediator;
    public ReceiptInspectionsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "ReceiptInspections.View")]
    public async Task<IActionResult> Get()
    {
        return Ok(await _mediator.Send(new GetReceiptInspectionsQuery()));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "ReceiptInspections.View")]
    public async Task<IActionResult> GetById(int id)
    {
        try { return Ok(await _mediator.Send(new GetReceiptInspectionByIdQuery { Id = id })); }
        catch (Exception ex) { return NotFound(new { Error = ex.Message }); }
    }

    [HttpPost]
    [Authorize(Policy = "ReceiptInspections.Create")]
    public async Task<IActionResult> Create([FromBody] CreateReceiptInspectionCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
