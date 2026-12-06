using ERPSystem.Application.Accounting.PaymentMethods.Commands;
using ERPSystem.Application.Accounting.PaymentMethods.Queries;
using ERPSystem.Application.Accounting.PaymentMethods.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PaymentMethodsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PaymentMethodsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "PaymentMethods.View")]
    public async Task<ActionResult<List<PaymentMethodDto>>> GetAll([FromQuery] bool onlyActive = true)
    {
        return Ok(await _mediator.Send(new GetPaymentMethodsQuery { OnlyActive = onlyActive }));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "PaymentMethods.View")]
    public async Task<ActionResult<PaymentMethodDto>> GetById(int id)
    {
        var result = await _mediator.Send(new GetPaymentMethodByIdQuery { Id = id });
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "PaymentMethods.Manage")]
    public async Task<ActionResult<int>> Create([FromBody] CreatePaymentMethodCommand command)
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

    [HttpPut("{id}")]
    [Authorize(Policy = "PaymentMethods.Manage")]
    public async Task<ActionResult<bool>> Update(int id, [FromBody] UpdatePaymentMethodCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var result = await _mediator.Send(command);
            return Ok(new { Success = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "PaymentMethods.Manage")]
    public async Task<ActionResult<bool>> Delete(int id)
    {
        try
        {
            var result = await _mediator.Send(new DeletePaymentMethodCommand { Id = id });
            return Ok(new { Success = result });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { Error = ex.Message });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
