   using ERPSystem.Application.Accounting.CostCenters;
using MediatR;
using Microsoft.AspNetCore.Mvc;

using ERPSystem.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize]
public class CostCentersController : ControllerBase
{
    private readonly IMediator _mediator;
    public CostCentersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var result = await _mediator.Send(new GetCostCentersQuery());
        return Ok(result);
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "CostCenters.Create")]
    public async Task<IActionResult> Create([FromBody] CreateCostCenterCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message, Inner = ex.InnerException?.Message }); }
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "CostCenters.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCostCenterCommand command)
    {
        try
        {
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "CostCenters.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeleteCostCenterCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
