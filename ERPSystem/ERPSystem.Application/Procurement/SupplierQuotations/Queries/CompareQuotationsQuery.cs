using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.SupplierQuotations.Queries;

public class CompareQuotationsQuery : IRequest<QuotationComparisonResultDto>
{
    public int PurchaseRequestId { get; set; }
}

public class QuotationComparisonResultDto
{
    public int PurchaseRequestId { get; set; }
    public List<QuotationComparisonItemDto> Items { get; set; } = new();
}

public class QuotationComparisonItemDto
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public decimal RequestedQuantity { get; set; }
    
    // VendorName -> UnitPrice
    public Dictionary<string, decimal> VendorPrices { get; set; } = new();
    
    public string BestVendorName { get; set; } = string.Empty;
    public decimal BestPrice { get; set; }
}

public class CompareQuotationsQueryHandler : IRequestHandler<CompareQuotationsQuery, QuotationComparisonResultDto>
{
    private readonly IERPDbContext _context;
    public CompareQuotationsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<QuotationComparisonResultDto> Handle(CompareQuotationsQuery request, CancellationToken cancellationToken)
    {
        var pr = await _context.PurchaseRequests
            .AsNoTracking()
            .Include(p => p.Lines)
                .ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseRequestId, cancellationToken)
            ?? throw new Exception("طلب الشراء غير موجود.");

        var quotations = await _context.SupplierQuotations
            .AsNoTracking()
            .Include(q => q.Vendor)
            .Include(q => q.Lines)
            .Where(q => q.PurchaseRequestId == request.PurchaseRequestId)
            .ToListAsync(cancellationToken);

        var result = new QuotationComparisonResultDto
        {
            PurchaseRequestId = request.PurchaseRequestId
        };

        foreach (var line in pr.Lines)
        {
            var compItem = new QuotationComparisonItemDto
            {
                ItemId = line.ItemId,
                ItemName = line.Item.NameAr,
                RequestedQuantity = line.Quantity
            };

            var prices = new Dictionary<string, decimal>();
            decimal bestPrice = decimal.MaxValue;
            string bestVendor = "";

            foreach (var q in quotations)
            {
                var qLine = q.Lines.FirstOrDefault(l => l.ItemId == line.ItemId);
                if (qLine != null)
                {
                    prices[q.Vendor.NameAr] = qLine.UnitPrice;
                    if (qLine.UnitPrice < bestPrice)
                    {
                        bestPrice = qLine.UnitPrice;
                        bestVendor = q.Vendor.NameAr;
                    }
                }
            }

            compItem.VendorPrices = prices;
            if (bestPrice != decimal.MaxValue)
            {
                compItem.BestPrice = bestPrice;
                compItem.BestVendorName = bestVendor;
            }

            result.Items.Add(compItem);
        }

        return result;
    }
}
