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

public class GetClearingsQuery : IRequest<List<ClearingTransactionDto>>
{
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
}

public class GetClearingsQueryHandler : IRequestHandler<GetClearingsQuery, List<ClearingTransactionDto>>
{
    private readonly IERPDbContext _context;
    public GetClearingsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ClearingTransactionDto>> Handle(GetClearingsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.ClearingTransactions
            .Include(c => c.Customer)
            .Include(c => c.Vendor)
            .AsQueryable();

        if (request.CustomerId.HasValue)
        {
            query = query.Where(c => c.CustomerId == request.CustomerId.Value);
        }

        if (request.VendorId.HasValue)
        {
            query = query.Where(c => c.VendorId == request.VendorId.Value);
        }

        return await query
            .OrderByDescending(c => c.TransactionDate)
            .Select(c => new ClearingTransactionDto
            {
                Id = c.Id,
                ClearingNumber = c.ClearingNumber,
                TransactionDate = c.TransactionDate,
                Amount = c.Amount,
                CustomerId = c.CustomerId,
                CustomerName = c.Customer.NameAr,
                VendorId = c.VendorId,
                VendorName = c.Vendor.NameAr, // Vendor uses NameAr
                JournalEntryId = c.JournalEntryId,
                Notes = c.Notes
            })
            .ToListAsync(cancellationToken);
    }
}
