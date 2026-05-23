using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Application.Accounting.Vouchers.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "Vouchers.View")]
public class VouchersController : ControllerBase
{
    private readonly IMediator _mediator;

    public VouchersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetVouchers(
        [FromQuery] VoucherType? type,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate)
    {
        var query = new ERPSystem.Application.Accounting.Vouchers.Queries.GetVouchersQuery
        {
            VoucherType = type,
            FromDate = fromDate,
            ToDate = toDate
        };
        var vouchers = await _mediator.Send(query);
        return Ok(vouchers);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetVoucherById(int id)
    {
        try
        {
            var voucher = await _mediator.Send(new ERPSystem.Application.Accounting.Vouchers.Queries.GetVoucherByIdQuery { Id = id });
            return Ok(voucher);
        }
        catch (Exception ex)
        {
            return NotFound(new { Error = ex.Message });
        }
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Vouchers.Create")]
    public async Task<IActionResult> CreateVoucher([FromBody] CreateVoucherCommand command)
    {
        try
        {
            var voucherId = await _mediator.Send(command);
            return Ok(new { Id = voucherId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Vouchers.Edit")]
    public async Task<IActionResult> UpdateVoucher(int id, [FromBody] UpdateVoucherCommand command)
    {
        try
        {
            command.Id = id;
            await _mediator.Send(command);
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Vouchers.Delete")]
    public async Task<IActionResult> DeleteVoucher(int id)
    {
        try
        {
            await _mediator.Send(new DeleteVoucherCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.InnerException?.Message ?? ex.Message });
        }
    }
}
