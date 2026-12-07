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

public class GetTradeInsQuery : IRequest<List<TradeInTransactionDto>>
{
    public string? SearchTerm { get; set; }
    public int? CustomerId { get; set; }
    public int? BranchId { get; set; }
    public int? UserId { get; set; }
}

public class GetTradeInsQueryHandler : IRequestHandler<GetTradeInsQuery, List<TradeInTransactionDto>>
{
    private readonly IERPDbContext _context;
    public GetTradeInsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<TradeInTransactionDto>> Handle(GetTradeInsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.TradeInTransactions
            .Include(t => t.Customer)
            .Include(t => t.Item)
            .Include(t => t.Branch)
            .Include(t => t.DestinationWarehouse)
            .Include(t => t.SalesInvoice)
            .Include(t => t.JournalEntry)
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            query = query.Where(t => t.TransactionNumber.Contains(request.SearchTerm) || t.SerialNumber.Contains(request.SearchTerm) || t.DeviceDescription.Contains(request.SearchTerm));
        }

        if (request.CustomerId.HasValue)
        {
            query = query.Where(t => t.CustomerId == request.CustomerId.Value);
        }

        if (request.BranchId.HasValue)
        {
            query = query.Where(t => t.BranchId == request.BranchId.Value);
        }

        var allowedBranchIds = await BranchAccessHelper.GetAllowedBranchIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedBranchIds != null)
        {
            query = query.Where(t => allowedBranchIds.Contains(t.BranchId));
        }

        return await query
            .OrderByDescending(t => t.TransactionDate)
            .Select(t => new TradeInTransactionDto
            {
                Id = t.Id,
                TransactionNumber = t.TransactionNumber,
                TransactionDate = t.TransactionDate,
                CustomerId = t.CustomerId,
                CustomerName = t.Customer.NameAr,
                ItemId = t.ItemId,
                ItemName = t.Item.NameAr,
                DeviceDescription = t.DeviceDescription,
                SerialNumber = t.SerialNumber,
                DeviceCondition = t.DeviceCondition,
                PurchasePrice = t.PurchasePrice,
                SettlementType = t.SettlementType,
                DestinationWarehouseId = t.DestinationWarehouseId,
                DestinationWarehouseName = t.DestinationWarehouse != null ? t.DestinationWarehouse.NameAr : null,
                BranchId = t.BranchId,
                BranchName = t.Branch.NameAr,
                SalesInvoiceId = t.SalesInvoiceId,
                SalesInvoiceNumber = t.SalesInvoice != null ? t.SalesInvoice.InvoiceNumber : null,
                JournalEntryId = t.JournalEntryId,
                JournalEntryNumber = t.JournalEntry != null ? t.JournalEntry.EntryNumber : null,
                Notes = t.Notes
            })
            .ToListAsync(cancellationToken);
    }
}
