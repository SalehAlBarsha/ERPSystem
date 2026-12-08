using ERPSystem.Application.Accounting.Currencies;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

 [ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize]
public class CurrenciesController : ControllerBase
{
    private readonly IMediator _mediator;
    public CurrenciesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Currencies.View")]
    public async Task<IActionResult> GetAll() => Ok(await _mediator.Send(new GetCurrenciesQuery()));

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Currencies.Create")]
    public async Task<IActionResult> Create([FromBody] CreateCurrencyCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Currencies.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCurrencyCommand command)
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
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Currencies.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _mediator.Send(new DeleteCurrencyCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("revalue")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Currencies.Edit")]
    public async Task<IActionResult> Revalue([FromBody] RevalueForeignCurrenciesCommand command)
    {
        try
        {
            var result = await _mediator.Send(command);
            return Ok(result);
        }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
