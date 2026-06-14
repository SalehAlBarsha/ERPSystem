using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.Sales.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Commands;

public class SalesQuoteLineInput
{
    public InvoiceLineType LineType { get; set; } = InvoiceLineType.Item;
    public int? ItemId { get; set; }
    public string? FreeTextDescription { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercentage { get; set; }
}

public class CreateSalesQuoteCommand : IRequest<int>
{
    public int CustomerId { get; set; }
    public int BranchId { get; set; }
    public DateTime QuoteDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? Notes { get; set; }
    public List<SalesQuoteLineInput> Lines { get; set; } = new();
}

public class CreateSalesQuoteCommandHandler : IRequestHandler<CreateSalesQuoteCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateSalesQuoteCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateSalesQuoteCommand request, CancellationToken cancellationToken)
    {
        // 1. Fetch prefix settings
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        var prefix = settings?.SalesQuotePrefix ?? "SQ-";

        // 2. Generate Number
        var todayStr = DateTime.Today.ToString("yyyyMMdd");
        var count = await _context.SalesQuotes.CountAsync(q => q.QuoteNumber.StartsWith($"{prefix}{todayStr}"), cancellationToken);
        var quoteNumber = $"{prefix}{todayStr}-{(count + 1):D3}";

        // 3. Create Quote entity
        var quote = new SalesQuote
        {
            QuoteNumber = quoteNumber,
            QuoteDate = request.QuoteDate,
            ExpiryDate = request.ExpiryDate ?? request.QuoteDate.AddDays(30),
            Status = QuoteStatus.Draft,
            CustomerId = request.CustomerId,
            BranchId = request.BranchId,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        // 4. Calculate amounts
        decimal subTotal = 0;
        decimal discountAmount = 0;

        foreach (var input in request.Lines)
        {
            var lineTotal = input.Quantity * input.UnitPrice;
            var lineDiscount = lineTotal * (input.DiscountPercentage / 100);
            var finalLineTotal = lineTotal - lineDiscount;

            subTotal += lineTotal;
            discountAmount += lineDiscount;

            quote.Lines.Add(new SalesQuoteLine
            {
                LineType = input.LineType,
                ItemId = input.ItemId,
                FreeTextDescription = input.FreeTextDescription,
                Quantity = input.Quantity,
                UnitPrice = input.UnitPrice,
                DiscountPercentage = input.DiscountPercentage,
                LineTotal = finalLineTotal
            });
        }

        quote.SubTotal = subTotal;
        quote.DiscountAmount = discountAmount;
        // Standard VAT is 15% (tax-exclusive)
        quote.TaxAmount = (subTotal - discountAmount) * 0.15m;
        quote.TotalAmount = (subTotal - discountAmount) + quote.TaxAmount;

        _context.SalesQuotes.Add(quote);
        await _context.SaveChangesAsync(cancellationToken);
        return quote.Id;
    }
}

public class UpdateSalesQuoteCommand : IRequest<bool>
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int BranchId { get; set; }
    public DateTime QuoteDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? Notes { get; set; }
    public QuoteStatus Status { get; set; }
    public List<SalesQuoteLineInput> Lines { get; set; } = new();
}

public class UpdateSalesQuoteCommandHandler : IRequestHandler<UpdateSalesQuoteCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSalesQuoteCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSalesQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await _context.SalesQuotes
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw new Exception("عرض السعر غير موجود.");

        if (quote.Status == QuoteStatus.Accepted || quote.Status == QuoteStatus.ConvertedToInvoice)
            throw new Exception("لا يمكن تعديل عرض سعر تم اعتماده أو تحويله لفاتورة.");

        quote.CustomerId = request.CustomerId;
        quote.BranchId = request.BranchId;
        quote.QuoteDate = request.QuoteDate;
        quote.ExpiryDate = request.ExpiryDate ?? request.QuoteDate.AddDays(30);
        quote.Status = request.Status;
        quote.Notes = request.Notes;
        quote.UpdatedAt = DateTime.UtcNow;

        // Clear existing lines
        _context.SalesQuoteLines.RemoveRange(quote.Lines);
        quote.Lines.Clear();

        // Re-calculate and add lines
        decimal subTotal = 0;
        decimal discountAmount = 0;

        foreach (var input in request.Lines)
        {
            var lineTotal = input.Quantity * input.UnitPrice;
            var lineDiscount = lineTotal * (input.DiscountPercentage / 100);
            var finalLineTotal = lineTotal - lineDiscount;

            subTotal += lineTotal;
            discountAmount += lineDiscount;

            quote.Lines.Add(new SalesQuoteLine
            {
                LineType = input.LineType,
                ItemId = input.ItemId,
                FreeTextDescription = input.FreeTextDescription,
                Quantity = input.Quantity,
                UnitPrice = input.UnitPrice,
                DiscountPercentage = input.DiscountPercentage,
                LineTotal = finalLineTotal
            });
        }

        quote.SubTotal = subTotal;
        quote.DiscountAmount = discountAmount;
        quote.TaxAmount = (subTotal - discountAmount) * 0.15m;
        quote.TotalAmount = (subTotal - discountAmount) + quote.TaxAmount;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteSalesQuoteCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteSalesQuoteCommandHandler : IRequestHandler<DeleteSalesQuoteCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteSalesQuoteCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteSalesQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await _context.SalesQuotes
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw new Exception("عرض السعر غير موجود.");

        if (quote.Status == QuoteStatus.ConvertedToInvoice)
            throw new Exception("لا يمكن حذف عرض سعر تم تحويله لفاتورة بالفعل.");

        _context.SalesQuotes.Remove(quote);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class ConvertQuoteToInvoiceCommand : IRequest<int>
{
    public int QuoteId { get; set; }
}

public class ConvertQuoteToInvoiceCommandHandler : IRequestHandler<ConvertQuoteToInvoiceCommand, int>
{
    private readonly IERPDbContext _context;
    public ConvertQuoteToInvoiceCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(ConvertQuoteToInvoiceCommand request, CancellationToken cancellationToken)
    {
        var quote = await _context.SalesQuotes
            .Include(q => q.Customer)
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.QuoteId, cancellationToken)
            ?? throw new Exception("عرض السعر غير موجود.");

        if (quote.Status == QuoteStatus.ConvertedToInvoice)
            throw new Exception("تم تحويل عرض السعر هذا بالفعل لفاتورة مبيعات.");

        // Fetch prefix settings for invoices
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        var prefix = settings?.SalesInvoicePrefix ?? "SINV-";

        var todayStr = DateTime.Today.ToString("yyyyMMdd");
        var count = await _context.SalesInvoices.CountAsync(i => i.InvoiceNumber.StartsWith($"{prefix}{todayStr}"), cancellationToken);
        var invoiceNumber = $"{prefix}{todayStr}-{(count + 1):D3}";

        var invoice = new SalesInvoice
        {
            InvoiceNumber = invoiceNumber,
            InvoiceDate = DateTime.Today,
            InvoiceType = SalesInvoiceType.Standard,
            Status = SalesInvoiceStatus.Draft,
            CustomerId = quote.CustomerId,
            BranchId = quote.BranchId,
            WarehouseId = settings?.DefaultSalesWarehouseId ?? 1, // fallback default warehouse
            PriceListId = settings?.DefaultSalesBranchId, // or null
            SubTotal = quote.SubTotal,
            DiscountAmount = quote.DiscountAmount,
            DiscountPercentage = quote.SubTotal > 0 ? (quote.DiscountAmount / quote.SubTotal) * 100 : 0,
            TaxAmount = quote.TaxAmount,
            TotalAmount = quote.TotalAmount,
            PaidAmount = 0m,
            RemainingAmount = quote.TotalAmount,
            SourceQuoteId = quote.Id,
            Notes = $"فاتورة محولة تلقائياً من عرض السعر رقم {quote.QuoteNumber}",
            CreatedAt = DateTime.UtcNow
        };

        int order = 1;
        foreach (var qLine in quote.Lines)
        {
            var lineDiscount = (qLine.Quantity * qLine.UnitPrice) * (qLine.DiscountPercentage / 100);
            invoice.Lines.Add(new SalesInvoiceLine
            {
                LineType = qLine.LineType,
                ItemId = qLine.ItemId,
                FreeTextDescription = qLine.FreeTextDescription,
                Quantity = qLine.Quantity,
                UnitPrice = qLine.UnitPrice,
                DiscountPercentage = qLine.DiscountPercentage,
                DiscountAmount = lineDiscount,
                TaxPercentage = 15m,
                TaxAmount = qLine.LineTotal * 0.15m,
                LineTotal = qLine.LineTotal,
                SourceQuoteLineId = qLine.Id,
                OriginalQuotePrice = qLine.UnitPrice,
                LineOrder = order++
            });
        }

        quote.Status = QuoteStatus.ConvertedToInvoice;
        quote.UpdatedAt = DateTime.UtcNow;

        _context.SalesInvoices.Add(invoice);
        await _context.SaveChangesAsync(cancellationToken);
        return invoice.Id;
    }
}
