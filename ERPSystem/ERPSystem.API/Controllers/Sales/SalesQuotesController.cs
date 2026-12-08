using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.Sales.Commands;
using ERPSystem.Application.Sales.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.Sales;

[ApiController]
[Route("api/sales/quotes")]
[Authorize]
public class SalesQuotesController : ControllerBase
{
    private readonly IMediator _mediator;
    public SalesQuotesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [Authorize(Policy = "SalesQuotes.View")]
    public async Task<IActionResult> Get([FromQuery] GetSalesQuotesQuery query)
    {
        query.UserId = User.IsSystemAdmin() ? null : User.GetUserId();
        return Ok(await _mediator.Send(query));
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "SalesQuotes.View")]
    public async Task<IActionResult> GetById(int id)
    {
        var quote = await _mediator.Send(new GetSalesQuoteByIdQuery { Id = id });
        if (quote == null) return NotFound();
        return Ok(quote);
    }

    [HttpPost]
    [Authorize(Policy = "SalesQuotes.Create")]
    public async Task<IActionResult> Create([FromBody] CreateSalesQuoteCommand command)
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
    [Authorize(Policy = "SalesQuotes.Edit")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSalesQuoteCommand command)
    {
        if (id != command.Id) return BadRequest(new { Error = "Id mismatch" });
        try
        {
            var success = await _mediator.Send(command);
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "SalesQuotes.Delete")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var success = await _mediator.Send(new DeleteSalesQuoteCommand { Id = id });
            if (!success) return NotFound();
            return NoContent();
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPost("{id}/convert")]
    [Authorize(Policy = "SalesInvoices.Create")]
    public async Task<IActionResult> ConvertToInvoice(int id)
    {
        try
        {
            var invoiceId = await _mediator.Send(new ConvertQuoteToInvoiceCommand { QuoteId = id });
            return Ok(new { InvoiceId = invoiceId });
        }
        catch (Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
