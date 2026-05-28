using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Procurement.Settings.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.Settings.Queries;

public class GetProcurementSettingsQuery : IRequest<ProcurementSettingsDto>
{
}

public class GetProcurementSettingsQueryHandler : IRequestHandler<GetProcurementSettingsQuery, ProcurementSettingsDto>
{
    private readonly IERPDbContext _context;
    public GetProcurementSettingsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<ProcurementSettingsDto> Handle(GetProcurementSettingsQuery request, CancellationToken cancellationToken)
    {
        var settings = await _context.ProcurementSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings == null)
            return new ProcurementSettingsDto();

        return new ProcurementSettingsDto
        {
            Id = settings.Id,
            PurchaseRequestPrefix = settings.PurchaseRequestPrefix,
            PurchaseOrderPrefix = settings.PurchaseOrderPrefix,
            GoodsReceiptPrefix = settings.GoodsReceiptPrefix,
            ReceiptInspectionPrefix = settings.ReceiptInspectionPrefix,
            RequireApprovalForPurchaseRequest = settings.RequireApprovalForPurchaseRequest,
            RequireApprovalForPurchaseOrder = settings.RequireApprovalForPurchaseOrder,
            DefaultInspectionTiming = settings.DefaultInspectionTiming,
            DefaultPurchaseOrderTerms = settings.DefaultPurchaseOrderTerms
        };
    }
}
