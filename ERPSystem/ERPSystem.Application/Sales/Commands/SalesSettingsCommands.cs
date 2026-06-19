using System;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.Sales.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Commands;

// 1. Update Sales Settings
public class UpdateSalesSettingsCommand : IRequest<bool>
{
    public string SalesInvoicePrefix { get; set; } = "SINV-";
    public string SalesQuotePrefix { get; set; } = "SQ-";
    public string TradeInPrefix { get; set; } = "TI-";
    public string ClearingPrefix { get; set; } = "CLR-";
    public InvoiceCorrectionMethod CorrectionMethod { get; set; }
    public bool RequireGuarantorForInstallments { get; set; }
    public bool RequireGuarantorPin { get; set; }
    public int? DefaultSalesBranchId { get; set; }
    public int? DefaultSalesWarehouseId { get; set; }
    public bool ShowOnlyAvailableItems { get; set; }
    public decimal DefaultTaxRate { get; set; }
    public bool AutoPostJournalEntries { get; set; }
    public bool SplitJournalEntries { get; set; }
}

public class UpdateSalesSettingsCommandHandler : IRequestHandler<UpdateSalesSettingsCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSalesSettingsCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSalesSettingsCommand request, CancellationToken cancellationToken)
    {
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings == null)
        {
            settings = new SalesSettings();
            _context.SalesSettings.Add(settings);
        }

        settings.SalesInvoicePrefix = request.SalesInvoicePrefix;
        settings.SalesQuotePrefix = request.SalesQuotePrefix;
        settings.TradeInPrefix = request.TradeInPrefix;
        settings.ClearingPrefix = request.ClearingPrefix;
        settings.CorrectionMethod = request.CorrectionMethod;
        settings.RequireGuarantorForInstallments = request.RequireGuarantorForInstallments;
        settings.RequireGuarantorPin = request.RequireGuarantorPin;
        settings.DefaultSalesBranchId = request.DefaultSalesBranchId;
        settings.DefaultSalesWarehouseId = request.DefaultSalesWarehouseId;
        settings.ShowOnlyAvailableItems = request.ShowOnlyAvailableItems;
        settings.DefaultTaxRate = request.DefaultTaxRate;
        settings.AutoPostJournalEntries = request.AutoPostJournalEntries;
        settings.SplitJournalEntries = request.SplitJournalEntries;
        settings.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// 2. Create Sales Posting Rule
public class CreateSalesPostingRuleCommand : IRequest<int>
{
    public string Name { get; set; } = string.Empty;
    public int? BranchId { get; set; }
    public int? ItemCategoryId { get; set; }
    public int? ItemId { get; set; }
    public int RevenueAccountId { get; set; }
    public int CostOfGoodsAccountId { get; set; }
    public int InventoryAccountId { get; set; }
    public int? DiscountAccountId { get; set; }
    public int? TaxAccountId { get; set; }
}

public class CreateSalesPostingRuleCommandHandler : IRequestHandler<CreateSalesPostingRuleCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateSalesPostingRuleCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateSalesPostingRuleCommand request, CancellationToken cancellationToken)
    {
        var rule = new SalesPostingRule
        {
            Name = request.Name,
            BranchId = request.BranchId,
            ItemCategoryId = request.ItemCategoryId,
            ItemId = request.ItemId,
            RevenueAccountId = request.RevenueAccountId,
            CostOfGoodsAccountId = request.CostOfGoodsAccountId,
            InventoryAccountId = request.InventoryAccountId,
            DiscountAccountId = request.DiscountAccountId,
            TaxAccountId = request.TaxAccountId,
            CreatedAt = DateTime.UtcNow
        };

        _context.SalesPostingRules.Add(rule);
        await _context.SaveChangesAsync(cancellationToken);
        return rule.Id;
    }
}

// 3. Update Sales Posting Rule
public class UpdateSalesPostingRuleCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? BranchId { get; set; }
    public int? ItemCategoryId { get; set; }
    public int? ItemId { get; set; }
    public int RevenueAccountId { get; set; }
    public int CostOfGoodsAccountId { get; set; }
    public int InventoryAccountId { get; set; }
    public int? DiscountAccountId { get; set; }
    public int? TaxAccountId { get; set; }
}

public class UpdateSalesPostingRuleCommandHandler : IRequestHandler<UpdateSalesPostingRuleCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSalesPostingRuleCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSalesPostingRuleCommand request, CancellationToken cancellationToken)
    {
        var rule = await _context.SalesPostingRules.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("قاعدة التوجيه المحاسبي غير موجودة.");

        rule.Name = request.Name;
        rule.BranchId = request.BranchId;
        rule.ItemCategoryId = request.ItemCategoryId;
        rule.ItemId = request.ItemId;
        rule.RevenueAccountId = request.RevenueAccountId;
        rule.CostOfGoodsAccountId = request.CostOfGoodsAccountId;
        rule.InventoryAccountId = request.InventoryAccountId;
        rule.DiscountAccountId = request.DiscountAccountId;
        rule.TaxAccountId = request.TaxAccountId;
        rule.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// 4. Delete Sales Posting Rule
public class DeleteSalesPostingRuleCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteSalesPostingRuleCommandHandler : IRequestHandler<DeleteSalesPostingRuleCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteSalesPostingRuleCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteSalesPostingRuleCommand request, CancellationToken cancellationToken)
    {
        var rule = await _context.SalesPostingRules.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("قاعدة التوجيه المحاسبي غير موجودة.");

        _context.SalesPostingRules.Remove(rule);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
