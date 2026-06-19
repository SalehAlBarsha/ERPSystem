using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Sales.DTOs;
using ERPSystem.Domain.Sales.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Queries;

public class GetSalesSettingsQuery : IRequest<SalesSettingsDto> { }

public class GetSalesSettingsQueryHandler : IRequestHandler<GetSalesSettingsQuery, SalesSettingsDto>
{
    private readonly IERPDbContext _context;
    public GetSalesSettingsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<SalesSettingsDto> Handle(GetSalesSettingsQuery request, CancellationToken cancellationToken)
    {
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings == null)
        {
            settings = new SalesSettings
            {
                SalesInvoicePrefix = "SINV-",
                SalesQuotePrefix = "SQ-",
                TradeInPrefix = "TI-",
                ClearingPrefix = "CLR-",
                CorrectionMethod = Domain.Sales.Enums.InvoiceCorrectionMethod.CancelAndRecreate,
                RequireGuarantorForInstallments = true,
                RequireGuarantorPin = true,
                ShowOnlyAvailableItems = false,
                DefaultTaxRate = 15m,
                AutoPostJournalEntries = false,
                SplitJournalEntries = false
            };
            _context.SalesSettings.Add(settings);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return new SalesSettingsDto
        {
            Id = settings.Id,
            SalesInvoicePrefix = settings.SalesInvoicePrefix,
            SalesQuotePrefix = settings.SalesQuotePrefix,
            TradeInPrefix = settings.TradeInPrefix,
            ClearingPrefix = settings.ClearingPrefix,
            CorrectionMethod = settings.CorrectionMethod,
            RequireGuarantorForInstallments = settings.RequireGuarantorForInstallments,
            RequireGuarantorPin = settings.RequireGuarantorPin,
            DefaultSalesBranchId = settings.DefaultSalesBranchId,
            DefaultSalesWarehouseId = settings.DefaultSalesWarehouseId,
            ShowOnlyAvailableItems = settings.ShowOnlyAvailableItems,
            DefaultTaxRate = settings.DefaultTaxRate,
            AutoPostJournalEntries = settings.AutoPostJournalEntries,
            SplitJournalEntries = settings.SplitJournalEntries
        };
    }
}

public class GetSalesPostingRulesQuery : IRequest<List<SalesPostingRuleDto>> { }

public class GetSalesPostingRulesQueryHandler : IRequestHandler<GetSalesPostingRulesQuery, List<SalesPostingRuleDto>>
{
    private readonly IERPDbContext _context;
    public GetSalesPostingRulesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SalesPostingRuleDto>> Handle(GetSalesPostingRulesQuery request, CancellationToken cancellationToken)
    {
        return await _context.SalesPostingRules
            .Include(r => r.Branch)
            .Include(r => r.ItemCategory)
            .Include(r => r.Item)
            .Include(r => r.RevenueAccount)
            .Include(r => r.CostOfGoodsAccount)
            .Include(r => r.InventoryAccount)
            .Include(r => r.DiscountAccount)
            .Include(r => r.TaxAccount)
            .Select(r => new SalesPostingRuleDto
            {
                Id = r.Id,
                Name = r.Name,
                BranchId = r.BranchId,
                BranchName = r.Branch != null ? r.Branch.NameAr : null,
                ItemCategoryId = r.ItemCategoryId,
                ItemCategoryName = r.ItemCategory != null ? r.ItemCategory.NameAr : null,
                ItemId = r.ItemId,
                ItemName = r.Item != null ? r.Item.NameAr : null,
                RevenueAccountId = r.RevenueAccountId,
                RevenueAccountName = r.RevenueAccount.AccountNameAr,
                RevenueAccountCode = r.RevenueAccount.AccountCode,
                CostOfGoodsAccountId = r.CostOfGoodsAccountId,
                CostOfGoodsAccountName = r.CostOfGoodsAccount.AccountNameAr,
                CostOfGoodsAccountCode = r.CostOfGoodsAccount.AccountCode,
                InventoryAccountId = r.InventoryAccountId,
                InventoryAccountName = r.InventoryAccount.AccountNameAr,
                InventoryAccountCode = r.InventoryAccount.AccountCode,
                DiscountAccountId = r.DiscountAccountId,
                DiscountAccountName = r.DiscountAccount != null ? r.DiscountAccount.AccountNameAr : null,
                DiscountAccountCode = r.DiscountAccount != null ? r.DiscountAccount.AccountCode : null,
                TaxAccountId = r.TaxAccountId,
                TaxAccountName = r.TaxAccount != null ? r.TaxAccount.AccountNameAr : null,
                TaxAccountCode = r.TaxAccount != null ? r.TaxAccount.AccountCode : null
            })
            .ToListAsync(cancellationToken);
    }
}
