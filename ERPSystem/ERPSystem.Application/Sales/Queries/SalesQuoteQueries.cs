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

public class GetSalesQuotesQuery : IRequest<List<SalesQuoteDto>>
{
    public string? SearchTerm { get; set; }
    public int? BranchId { get; set; }
    public int? CustomerId { get; set; }
    public string? Status { get; set; }
    public int? UserId { get; set; }
}

public class GetSalesQuotesQueryHandler : IRequestHandler<GetSalesQuotesQuery, List<SalesQuoteDto>>
{
    private readonly IERPDbContext _context;
    public GetSalesQuotesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SalesQuoteDto>> Handle(GetSalesQuotesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.SalesQuotes
            .Include(q => q.Customer)
            .Include(q => q.Branch)
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            query = query.Where(q => q.QuoteNumber.Contains(request.SearchTerm) || (q.Notes != null && q.Notes.Contains(request.SearchTerm)));
        }

        if (request.BranchId.HasValue)
        {
            query = query.Where(q => q.BranchId == request.BranchId.Value);
        }

        var allowedBranchIds = await BranchAccessHelper.GetAllowedBranchIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedBranchIds != null)
        {
            query = query.Where(q => allowedBranchIds.Contains(q.BranchId));
        }

        if (request.CustomerId.HasValue)
        {
            query = query.Where(q => q.CustomerId == request.CustomerId.Value);
        }

        if (!string.IsNullOrEmpty(request.Status) && Enum.TryParse<Domain.Sales.Enums.QuoteStatus>(request.Status, out var statusEnum))
        {
            query = query.Where(q => q.Status == statusEnum);
        }

        return await query
            .OrderByDescending(q => q.QuoteDate)
            .Select(q => new SalesQuoteDto
            {
                Id = q.Id,
                QuoteNumber = q.QuoteNumber,
                QuoteDate = q.QuoteDate,
                ExpiryDate = q.ExpiryDate,
                Status = q.Status,
                CustomerId = q.CustomerId,
                CustomerName = q.Customer.NameAr,
                BranchId = q.BranchId,
                BranchName = q.Branch.NameAr,
                SubTotal = q.SubTotal,
                DiscountAmount = q.DiscountAmount,
                TaxAmount = q.TaxAmount,
                TotalAmount = q.TotalAmount,
                Notes = q.Notes
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetSalesQuoteByIdQuery : IRequest<SalesQuoteDto?>
{
    public int Id { get; set; }
}

public class GetSalesQuoteByIdQueryHandler : IRequestHandler<GetSalesQuoteByIdQuery, SalesQuoteDto?>
{
    private readonly IERPDbContext _context;
    public GetSalesQuoteByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<SalesQuoteDto?> Handle(GetSalesQuoteByIdQuery request, CancellationToken cancellationToken)
    {
        var quote = await _context.SalesQuotes
            .Include(q => q.Customer)
            .Include(q => q.Branch)
            .Include(q => q.Lines).ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(q => q.Id == request.Id, cancellationToken);

        if (quote == null) return null;

        return new SalesQuoteDto
        {
            Id = quote.Id,
            QuoteNumber = quote.QuoteNumber,
            QuoteDate = quote.QuoteDate,
            ExpiryDate = quote.ExpiryDate,
            Status = quote.Status,
            CustomerId = quote.CustomerId,
            CustomerName = quote.Customer.NameAr,
            BranchId = quote.BranchId,
            BranchName = quote.Branch.NameAr,
            SubTotal = quote.SubTotal,
            DiscountAmount = quote.DiscountAmount,
            TaxAmount = quote.TaxAmount,
            TotalAmount = quote.TotalAmount,
            Notes = quote.Notes,
            Lines = quote.Lines.Select(l => new SalesQuoteLineDto
            {
                Id = l.Id,
                SalesQuoteId = l.SalesQuoteId,
                LineType = l.LineType,
                ItemId = l.ItemId,
                ItemName = l.Item != null ? l.Item.NameAr : null,
                ItemCode = l.Item != null ? l.Item.ItemCode : null,
                FreeTextDescription = l.FreeTextDescription,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountPercentage = l.DiscountPercentage,
                LineTotal = l.LineTotal
            }).ToList()
        };
    }
}
