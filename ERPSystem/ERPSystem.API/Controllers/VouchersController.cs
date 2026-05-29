using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Application.Accounting.Vouchers.Commands;
using ERPSystem.Application.Accounting.Vouchers.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class VouchersController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IAuthorizationService _authService;

    public VouchersController(IMediator mediator, IAuthorizationService authService)
    {
        _mediator = mediator;
        _authService = authService;
    }

    private async Task<bool> CheckPermission(string permission)
    {
        var result = await _authService.AuthorizeAsync(User, permission);
        return result.Succeeded;
    }

    [HttpGet]
    public async Task<IActionResult> GetVouchers(
        [FromQuery] VoucherType? type,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate)
    {
        if (type == null) return BadRequest(new { Error = "VoucherType is required" });

        var policy = type == VoucherType.Receipt ? "ReceiptVouchers.View" : "PaymentVouchers.View";
        if (!await CheckPermission(policy)) return Forbid();

        var query = new GetVouchersQuery
        {
            VoucherType = type,
            FromDate = fromDate,
            ToDate = toDate
        };
        var vouchers = await _mediator.Send(query);
        return Ok(vouchers);
    }

    [HttpGet("paged")]
    public async Task<IActionResult> GetVouchersPaged(
        [FromQuery] VoucherType? type,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? search,
        [FromQuery] int pageNumber = 0,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortLabel = null,
        [FromQuery] string? sortDirection = null)
    {
        if (type == null) return BadRequest(new { Error = "VoucherType is required" });

        var policy = type == VoucherType.Receipt ? "ReceiptVouchers.View" : "PaymentVouchers.View";
        if (!await CheckPermission(policy)) return Forbid();

        var query = new GetVouchersPagedQuery
        {
            VoucherType = type,
            FromDate = fromDate,
            ToDate = toDate,
            Search = search,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SortLabel = sortLabel,
            SortDirection = sortDirection
        };
        var vouchers = await _mediator.Send(query);
        return Ok(vouchers);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetVoucherById(int id)
    {
        try
        {
            var voucher = await _mediator.Send(new GetVoucherByIdQuery { Id = id });
            if (voucher == null) return NotFound();

            var policy = voucher.VoucherType == VoucherType.Receipt ? "ReceiptVouchers.View" : "PaymentVouchers.View";
            if (!await CheckPermission(policy)) return Forbid();

            return Ok(voucher);
        }
        catch (Exception ex)
        {
            return NotFound(new { Error = ex.Message });
        }
    }

    [HttpPost]
    public async Task<IActionResult> CreateVoucher([FromBody] CreateVoucherCommand command)
    {
        try
        {
            var policy = command.VoucherType == VoucherType.Receipt ? "ReceiptVouchers.Create" : "PaymentVouchers.Create";
            if (!await CheckPermission(policy)) return Forbid();

            var voucherId = await _mediator.Send(command);
            return Ok(new { Id = voucherId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateVoucher(int id, [FromBody] UpdateVoucherCommand command)
    {
        try
        {
            var voucher = await _mediator.Send(new GetVoucherByIdQuery { Id = id });
            if (voucher == null) return NotFound();

            var policy = voucher.VoucherType == VoucherType.Receipt ? "ReceiptVouchers.Edit" : "PaymentVouchers.Edit";
            if (!await CheckPermission(policy)) return Forbid();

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
    public async Task<IActionResult> DeleteVoucher(int id)
    {
        try
        {
            var voucher = await _mediator.Send(new GetVoucherByIdQuery { Id = id });
            if (voucher == null) return NotFound();

            var policy = voucher.VoucherType == VoucherType.Receipt ? "ReceiptVouchers.Delete" : "PaymentVouchers.Delete";
            if (!await CheckPermission(policy)) return Forbid();

            await _mediator.Send(new DeleteVoucherCommand { Id = id });
            return Ok(new { Success = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.InnerException?.Message ?? ex.Message });
        }
    }
}
