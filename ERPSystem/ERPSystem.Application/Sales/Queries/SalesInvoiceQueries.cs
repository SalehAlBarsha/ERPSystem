using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Sales.DTOs;
using ERPSystem.Application.System.Services;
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
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public int? UserId { get; set; }
}

public class GetSalesInvoicesQueryHandler : IRequestHandler<GetSalesInvoicesQuery, List<SalesInvoiceDto>>
{
    private readonly IERPDbContext _context;
    public GetSalesInvoicesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SalesInvoiceDto>> Handle(GetSalesInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.SalesInvoices
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            query = query.Where(i => i.InvoiceNumber.Contains(request.SearchTerm) || (i.Notes != null && i.Notes.Contains(request.SearchTerm)));
        }

        if (request.BranchId.HasValue)
        {
            query = query.Where(i => i.BranchId == request.BranchId.Value);
        }

        var allowedBranchIds = await BranchAccessHelper.GetAllowedBranchIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedBranchIds != null)
        {
            query = query.Where(i => allowedBranchIds.Contains(i.BranchId));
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

        var list = await query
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
                JournalEntryNumber = i.JournalEntry != null ? i.JournalEntry.EntryNumber : null,
                ModifiedFromInvoiceId = i.ModifiedFromInvoiceId,
                Notes = i.Notes
            })
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        if (list.Count == 0)
            return list;

        // Fetch matching vouchers and movements
        var invoiceNumbers = list.Select(i => i.InvoiceNumber).ToList();
        var vouchers = await _context.Vouchers
            .AsNoTracking()
            .Where(v => v.VoucherType == ERPSystem.Domain.Accounting.Enums.VoucherType.Receipt
                     && v.Reference != null
                     && invoiceNumbers.Contains(v.Reference))
            .Select(v => new { v.Id, v.VoucherNumber, Reference = v.Reference!, v.JournalEntryId, JournalEntryNumber = v.JournalEntry != null ? v.JournalEntry.EntryNumber : null })
            .ToListAsync(cancellationToken);

        var movements = await _context.InventoryMovements
            .AsNoTracking()
            .Where(m => m.Reference != null && invoiceNumbers.Contains(m.Reference))
            .Select(m => new { m.Id, Reference = m.Reference!, m.JournalEntryId, JournalEntryNumber = m.JournalEntry != null ? m.JournalEntry.EntryNumber : null })
            .ToListAsync(cancellationToken);

        var voucherDict = vouchers
            .GroupBy(v => v.Reference)
            .ToDictionary(g => g.Key, g => g.First());

        var movementDict = movements
            .GroupBy(m => m.Reference)
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var dto in list)
        {
            if (voucherDict.TryGetValue(dto.InvoiceNumber, out var v))
            {
                dto.PaymentVoucherId = v.Id;
                dto.PaymentVoucherNumber = v.VoucherNumber;
                dto.PaymentJournalEntryId = v.JournalEntryId;
                dto.PaymentJournalEntryNumber = v.JournalEntryNumber;
            }
            if (movementDict.TryGetValue(dto.InvoiceNumber, out var m))
            {
                dto.CostJournalEntryId = m.JournalEntryId;
                dto.CostJournalEntryNumber = m.JournalEntryNumber;
            }
        }

        return list;
    }
}

public class GetSalesInvoiceByIdQuery : IRequest<SalesInvoiceDto?>
{
    public int Id { get; set; }
    public int? UserId { get; set; }
}

public class GetSalesInvoiceByIdQueryHandler : IRequestHandler<GetSalesInvoiceByIdQuery, SalesInvoiceDto?>
{
    private readonly IERPDbContext _context;
    public GetSalesInvoiceByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<SalesInvoiceDto?> Handle(GetSalesInvoiceByIdQuery request, CancellationToken cancellationToken)
    {
        var invoice = await _context.SalesInvoices
            .AsNoTracking()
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
            .Include(i => i.Payments).ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (invoice == null) return null;

        if (!await BranchAccessHelper.HasBranchAccessAsync(_context, request.UserId, invoice.BranchId, cancellationToken))
            return null;

        var voucher = await _context.Vouchers
            .Include(v => v.JournalEntry)
            .Where(v => v.VoucherType == ERPSystem.Domain.Accounting.Enums.VoucherType.Receipt && v.Reference == invoice.InvoiceNumber)
            .Select(v => new { v.Id, v.VoucherNumber, v.JournalEntryId, JournalEntryNumber = v.JournalEntry != null ? v.JournalEntry.EntryNumber : null })
            .FirstOrDefaultAsync(cancellationToken);

        var movement = await _context.InventoryMovements
            .Include(m => m.JournalEntry)
            .Where(m => m.Reference == invoice.InvoiceNumber)
            .Select(m => new { m.JournalEntryId, JournalEntryNumber = m.JournalEntry != null ? m.JournalEntry.EntryNumber : null })
            .FirstOrDefaultAsync(cancellationToken);

        var dto = new SalesInvoiceDto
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
            CostJournalEntryId = movement?.JournalEntryId,
            CostJournalEntryNumber = movement?.JournalEntryNumber,
            PaymentJournalEntryId = voucher?.JournalEntryId,
            PaymentJournalEntryNumber = voucher?.JournalEntryNumber,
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
            }).ToList(),
            Payments = invoice.Payments.Select(p => new SalesInvoicePaymentDto
            {
                Id = p.Id,
                PaymentMethodId = p.PaymentMethodId,
                PaymentMethodName = p.PaymentMethod.NameAr,
                Amount = p.Amount,
                Reference = p.Reference
            }).ToList()
        };

        if (voucher != null)
        {
            dto.PaymentVoucherId = voucher.Id;
            dto.PaymentVoucherNumber = voucher.VoucherNumber;
        }

        return dto;
    }
}
