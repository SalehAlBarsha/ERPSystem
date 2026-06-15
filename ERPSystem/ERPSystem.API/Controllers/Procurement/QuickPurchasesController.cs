using ERPSystem.Application.Procurement.Commands;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Procurement;

[ApiController]
[Route("api/procurement/quick-purchases")]
[Authorize]
public class QuickPurchasesController : ControllerBase
{
    private readonly IMediator _mediator;
    public QuickPurchasesController(IMediator mediator) => _mediator = mediator;

    [HttpPost]
    [Authorize(Policy = "GoodsReceipts.Create")] // Reusing the GoodsReceipts.Create policy for quick purchases
    public async Task<IActionResult> Create([FromBody] CreateQuickPurchaseCommand command)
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
}
