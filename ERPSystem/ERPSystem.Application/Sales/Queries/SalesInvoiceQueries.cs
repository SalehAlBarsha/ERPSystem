using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Sales.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Queries;

public class GetSalesInvoicesQuery : IRequest<List<SalesInvoiceDto>>
{
    public string? SearchTerm { get; set; }
    public int? BranchId { get; set; }
    public int? CustomerId { get; set; }
    public string? Status { get; set; }
    public string? InvoiceType { get; set; }
}

public class GetSalesInvoicesQueryHandler : IRequestHandler<GetSalesInvoicesQuery, List<SalesInvoiceDto>>
{
    private readonly IERPDbContext _context;
    public GetSalesInvoicesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SalesInvoiceDto>> Handle(GetSalesInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Branch)
            .Include(i => i.Warehouse)
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            query = query.Where(i => i.InvoiceNumber.Contains(request.SearchTerm) || (i.Notes != null && i.Notes.Contains(request.SearchTerm)));
        }

        if (request.BranchId.HasValue)
        {
            query = query.Where(i => i.BranchId == request.BranchId.Value);
        }

        if (request.CustomerId.HasValue)
        {
            query = query.Where(i => i.CustomerId == request.CustomerId.Value);
        }

        if (!string.IsNullOrEmpty(request.Status) && Enum.TryParse<Domain.Sales.Enums.SalesInvoiceStatus>(request.Status, out var statusEnum))
        {
            query = query.Where(i => i.Status == statusEnum);
        }

        if (!string.IsNullOrEmpty(request.InvoiceType) && Enum.TryParse<Domain.Sales.Enums.SalesInvoiceType>(request.InvoiceType, out var typeEnum))
        {
            query = query.Where(i => i.InvoiceType == typeEnum);
        }

        return await query
            .OrderByDescending(i => i.InvoiceDate)
            .Select(i => new SalesInvoiceDto
            {
                Id = i.Id,
                InvoiceNumber = i.InvoiceNumber,
                InvoiceDate = i.InvoiceDate,
                InvoiceType = i.InvoiceType,
                Status = i.Status,
                CustomerId = i.CustomerId,
                CustomerName = i.Customer.NameAr,
                BranchId = i.BranchId,
                BranchName = i.Branch.NameAr,
                WarehouseId = i.WarehouseId,
                WarehouseName = i.Warehouse.NameAr,
                PriceListId = i.PriceListId,
                SubTotal = i.SubTotal,
                DiscountAmount = i.DiscountAmount,
                DiscountPercentage = i.DiscountPercentage,
                TaxAmount = i.TaxAmount,
                TotalAmount = i.TotalAmount,
                PaidAmount = i.PaidAmount,
                RemainingAmount = i.RemainingAmount,
                GuarantorEmployeeId = i.GuarantorEmployeeId,
                SourceQuoteId = i.SourceQuoteId,
                JournalEntryId = i.JournalEntryId,
                ModifiedFromInvoiceId = i.ModifiedFromInvoiceId,
                Notes = i.Notes
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetSalesInvoiceByIdQuery : IRequest<SalesInvoiceDto?>
{
    public int Id { get; set; }
}

public class GetSalesInvoiceByIdQueryHandler : IRequestHandler<GetSalesInvoiceByIdQuery, SalesInvoiceDto?>
{
    private readonly IERPDbContext _context;
    public GetSalesInvoiceByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<SalesInvoiceDto?> Handle(GetSalesInvoiceByIdQuery request, CancellationToken cancellationToken)
    {
        var invoice = await _context.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Branch)
            .Include(i => i.Warehouse)
            .Include(i => i.PriceList)
            .Include(i => i.GuarantorEmployee)
            .Include(i => i.SourceQuote)
            .Include(i => i.JournalEntry)
            .Include(i => i.ModifiedFromInvoice)
            .Include(i => i.Lines).ThenInclude(l => l.Item)
            .Include(i => i.Lines).ThenInclude(l => l.ItemSerial)
            .Include(i => i.Installments)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice == null) return null;

        return new SalesInvoiceDto
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            InvoiceDate = invoice.InvoiceDate,
            InvoiceType = invoice.InvoiceType,
            Status = invoice.Status,
            CustomerId = invoice.CustomerId,
            CustomerName = invoice.Customer.NameAr,
            BranchId = invoice.BranchId,
            BranchName = invoice.Branch.NameAr,
            WarehouseId = invoice.WarehouseId,
            WarehouseName = invoice.Warehouse.NameAr,
            PriceListId = invoice.PriceListId,
            PriceListName = invoice.PriceList != null ? invoice.PriceList.NameAr : null,
            SubTotal = invoice.SubTotal,
            DiscountAmount = invoice.DiscountAmount,
            DiscountPercentage = invoice.DiscountPercentage,
            TaxAmount = invoice.TaxAmount,
            TotalAmount = invoice.TotalAmount,
            PaidAmount = invoice.PaidAmount,
            RemainingAmount = invoice.RemainingAmount,
            GuarantorEmployeeId = invoice.GuarantorEmployeeId,
            GuarantorEmployeeName = invoice.GuarantorEmployee != null ? $"{invoice.GuarantorEmployee.FirstNameAr} {invoice.GuarantorEmployee.LastNameAr}" : null,
            GuarantorPinSignature = invoice.GuarantorPinSignature,
            CustomerSignature = invoice.CustomerSignature,
            SourceQuoteId = invoice.SourceQuoteId,
            SourceQuoteNumber = invoice.SourceQuote != null ? invoice.SourceQuote.QuoteNumber : null,
            JournalEntryId = invoice.JournalEntryId,
            JournalEntryNumber = invoice.JournalEntry != null ? invoice.JournalEntry.EntryNumber : null,
            ModifiedFromInvoiceId = invoice.ModifiedFromInvoiceId,
            ModifiedFromInvoiceNumber = invoice.ModifiedFromInvoice != null ? invoice.ModifiedFromInvoice.InvoiceNumber : null,
            Notes = invoice.Notes,
            Lines = invoice.Lines.Select(l => new SalesInvoiceLineDto
            {
                Id = l.Id,
                SalesInvoiceId = l.SalesInvoiceId,
                LineType = l.LineType,
                ItemId = l.ItemId,
                ItemName = l.Item != null ? l.Item.NameAr : null,
                ItemCode = l.Item != null ? l.Item.ItemCode : null,
                ItemSerialId = l.ItemSerialId,
                ItemSerialNumber = l.ItemSerial != null ? l.ItemSerial.SerialNumber : null,
                FreeTextDescription = l.FreeTextDescription,
                SourceQuoteLineId = l.SourceQuoteLineId,
                OriginalQuotePrice = l.OriginalQuotePrice,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountPercentage = l.DiscountPercentage,
                DiscountAmount = l.DiscountAmount,
                TaxPercentage = l.TaxPercentage,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal,
                CostPrice = l.CostPrice,
                ProfitAmount = l.ProfitAmount,
                LineOrder = l.LineOrder
            }).ToList(),
            Installments = invoice.Installments.Select(ins => new InstallmentScheduleDto
            {
                Id = ins.Id,
                SalesInvoiceId = ins.SalesInvoiceId,
                SalesInvoiceNumber = invoice.InvoiceNumber,
                InstallmentNumber = ins.InstallmentNumber,
                DueDate = ins.DueDate,
                Amount = ins.Amount,
                PaidAmount = ins.PaidAmount,
                RemainingAmount = ins.RemainingAmount,
                Status = ins.Status,
                PaidDate = ins.PaidDate,
                PosPaymentId = ins.PosPaymentId,
                Notes = ins.Notes
            }).ToList()
        };
    }
}
