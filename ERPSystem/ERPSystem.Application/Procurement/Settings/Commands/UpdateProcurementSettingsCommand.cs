using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.Procurement.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.Settings.Commands;

public class UpdateProcurementSettingsCommand : IRequest<bool>
{
    public string PurchaseRequestPrefix { get; set; } = string.Empty;
    public string PurchaseOrderPrefix { get; set; } = string.Empty;
    public string GoodsReceiptPrefix { get; set; } = string.Empty;
    public string ReceiptInspectionPrefix { get; set; } = string.Empty;
    public bool RequireApprovalForPurchaseRequest { get; set; }
    public bool RequireApprovalForPurchaseOrder { get; set; }
    public InspectionTiming DefaultInspectionTiming { get; set; }
    public string? DefaultPurchaseOrderTerms { get; set; }
}

public class UpdateProcurementSettingsCommandHandler : IRequestHandler<UpdateProcurementSettingsCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateProcurementSettingsCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateProcurementSettingsCommand request, CancellationToken cancellationToken)
    {
        var settings = await _context.ProcurementSettings.FirstOrDefaultAsync(cancellationToken);
        
        if (settings == null)
        {
            settings = new ERPSystem.Domain.Procurement.Entities.ProcurementSettings();
            _context.ProcurementSettings.Add(settings);
        }

        settings.PurchaseRequestPrefix = request.PurchaseRequestPrefix;
        settings.PurchaseOrderPrefix = request.PurchaseOrderPrefix;
        settings.GoodsReceiptPrefix = request.GoodsReceiptPrefix;
        settings.ReceiptInspectionPrefix = request.ReceiptInspectionPrefix;
        settings.RequireApprovalForPurchaseRequest = request.RequireApprovalForPurchaseRequest;
        settings.RequireApprovalForPurchaseOrder = request.RequireApprovalForPurchaseOrder;
        settings.DefaultInspectionTiming = request.DefaultInspectionTiming;
        settings.DefaultPurchaseOrderTerms = request.DefaultPurchaseOrderTerms;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
