using ERPSystem.Application.Sales.Commands;
using ERPSystem.Application.Sales.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Sales;

[ApiController]
[Route("api/sales/invoices")]
[Authorize]
public class SalesInvoicesController : ControllerBase
{
    private readonly IMediator _mediator;
    public SalesInvoicesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] GetSalesInvoicesQuery query)
    {
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var invoice = await _mediator.Send(new GetSalesInvoiceByIdQuery { Id = id });
        if (invoice == null) return NotFound();
        return Ok(invoice);
    }

    [HttpPost]
    [Authorize(Policy = "SalesInvoices.Create")]
    public async Task<IActionResult> Create([FromBody] CreateSalesInvoiceCommand command)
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
    [Authorize(Policy = "SalesInvoices.Create")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSalesInvoiceCommand command)
    {
        try
        {
            command.Id = id;
            var success = await _mediator.Send(command);
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/post")]
    [Authorize(Policy = "SalesInvoices.Post")]
    public async Task<IActionResult> PostInvoice(int id)
    {
        try
        {
            var success = await _mediator.Send(new PostSalesInvoiceCommand { InvoiceId = id });
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/cancel")]
    [Authorize(Policy = "SalesInvoices.Cancel")]
    public async Task<IActionResult> CancelInvoice(int id)
    {
        try
        {
            var success = await _mediator.Send(new CancelSalesInvoiceCommand { InvoiceId = id });
            return Ok(new { Success = success });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("reports/debt-aging")]
    [Authorize(Policy = "Sales.DebtReport.View")]
    public async Task<IActionResult> GetDebtAging([FromQuery] GetDebtAgingQuery query)
    {
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("reports/device-lifecycle/{serialNumber}")]
    public async Task<IActionResult> GetDeviceLifecycle(string serialNumber)
    {
        var lifecycle = await _mediator.Send(new GetDeviceLifecycleQuery { SerialNumber = serialNumber });
        if (lifecycle == null) return NotFound();
        return Ok(lifecycle);
    }

    [HttpGet("reports/profitability")]
    [Authorize(Policy = "Sales.ViewCostAndProfit")]
    public async Task<IActionResult> GetProfitability([FromQuery] GetProfitabilityQuery query)
    {
        return Ok(await _mediator.Send(query));
    }
}
