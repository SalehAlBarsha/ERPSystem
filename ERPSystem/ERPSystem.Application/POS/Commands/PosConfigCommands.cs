using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Commands;

public class CreatePosConfigCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsMaster { get; set; }

    public int? BranchId { get; set; }
    public int DefaultWarehouseId { get; set; }
    public bool AllowMultipleWarehouses { get; set; }

    public int DefaultPriceListId { get; set; }
    public int CashPaymentMethodId { get; set; }

    public int? RevenueAccountId { get; set; }
    public int? CostOfGoodsAccountId { get; set; }
    public int? InventoryAccountId { get; set; }
    public int? TaxAccountId { get; set; }
    public int? DiscountAccountId { get; set; }
    public int? CustomerReceivableAccountId { get; set; }

    public int? DefaultCustomerId { get; set; }
    public int? SafeId { get; set; }
    public int? CostCenterId { get; set; }

    public bool EnableTax { get; set; } = true;
    public decimal TaxRate { get; set; }
    public bool TaxInclusive { get; set; }
    public int RefundDaysLimit { get; set; } = 30;
    public decimal CashDropThreshold { get; set; }
    public bool AllowNegativeInventory { get; set; }
    public bool AllowCreditSale { get; set; }
    public bool RequireCustomerForCredit { get; set; } = true;

    public string? ReceiptHeader { get; set; }
    public string? ReceiptFooter { get; set; }
    public string? PrinterName { get; set; }
    public PrinterType PrinterType { get; set; }
    public int PrinterWidth { get; set; } = 80;

    public List<PosConfigPaymentMethodInputDto> AllowedPaymentMethods { get; set; } = new();
    public List<int> AllowedWarehouseIds { get; set; } = new();
}

public class CreatePosConfigCommandHandler : IRequestHandler<CreatePosConfigCommand, int>
{
    private readonly IERPDbContext _context;
    public CreatePosConfigCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreatePosConfigCommand request, CancellationToken cancellationToken)
    {
        if (await _context.PosConfigs.AnyAsync(c => c.Code == request.Code, cancellationToken))
            throw new Exception("كود نقطة البيع موجود مسبقاً.");

        if (request.IsMaster)
        {
            // Reset existing master POS
            var masters = await _context.PosConfigs.Where(c => c.IsMaster).ToListAsync(cancellationToken);
            foreach (var m in masters) m.IsMaster = false;
        }

        var entity = new PosConfig
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            IsMaster = request.IsMaster,
            IsActive = request.IsActive,
            BranchId = request.BranchId,
            DefaultWarehouseId = request.DefaultWarehouseId,
            AllowMultipleWarehouses = request.AllowMultipleWarehouses,
            DefaultPriceListId = request.DefaultPriceListId,
            CashPaymentMethodId = request.CashPaymentMethodId,
            RevenueAccountId = request.RevenueAccountId,
            CostOfGoodsAccountId = request.CostOfGoodsAccountId,
            InventoryAccountId = request.InventoryAccountId,
            TaxAccountId = request.TaxAccountId,
            DiscountAccountId = request.DiscountAccountId,
            CustomerReceivableAccountId = request.CustomerReceivableAccountId,
            DefaultCustomerId = request.DefaultCustomerId,
            SafeId = request.SafeId,
            CostCenterId = request.CostCenterId,
            TaxRate = request.EnableTax ? request.TaxRate : 0m,
            EnableTax = request.EnableTax,
            TaxInclusive = request.EnableTax && request.TaxInclusive,
            RefundDaysLimit = request.RefundDaysLimit,
            CashDropThreshold = request.CashDropThreshold,
            AllowNegativeInventory = request.AllowNegativeInventory,
            AllowCreditSale = request.AllowCreditSale,
            RequireCustomerForCredit = request.RequireCustomerForCredit,
            ReceiptHeader = request.ReceiptHeader,
            ReceiptFooter = request.ReceiptFooter,
            PrinterName = request.PrinterName,
            PrinterType = request.PrinterType,
            PrinterWidth = request.PrinterWidth,
            CreatedAt = DateTime.UtcNow
        };

        // Add warehouses mapping
        foreach (var whId in request.AllowedWarehouseIds)
        {
            entity.Warehouses.Add(new PosConfigWarehouse
            {
                WarehouseId = whId,
                IsDefault = whId == request.DefaultWarehouseId
            });
        }

        // Add payment methods mapping
        int order = 1;
        foreach (var pm in request.AllowedPaymentMethods)
        {
            entity.PaymentMethods.Add(new PosConfigPaymentMethod
            {
                PaymentMethodId = pm.PaymentMethodId,
                RequiresReference = pm.RequiresReference,
                BankId = pm.BankId,
                IsDefault = pm.PaymentMethodId == request.CashPaymentMethodId,
                SortOrder = order++
            });
        }

        _context.PosConfigs.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdatePosConfigCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; }
    public bool IsMaster { get; set; }

    public int? BranchId { get; set; }
    public int DefaultWarehouseId { get; set; }
    public bool AllowMultipleWarehouses { get; set; }

    public int DefaultPriceListId { get; set; }
    public int CashPaymentMethodId { get; set; }

    public int? RevenueAccountId { get; set; }
    public int? CostOfGoodsAccountId { get; set; }
    public int? InventoryAccountId { get; set; }
    public int? TaxAccountId { get; set; }
    public int? DiscountAccountId { get; set; }
    public int? CustomerReceivableAccountId { get; set; }

    public int? DefaultCustomerId { get; set; }
    public int? SafeId { get; set; }
    public int? CostCenterId { get; set; }

    public bool EnableTax { get; set; } = true;
    public decimal TaxRate { get; set; }
    public bool TaxInclusive { get; set; }
    public int RefundDaysLimit { get; set; }
    public decimal CashDropThreshold { get; set; }
    public bool AllowNegativeInventory { get; set; }
    public bool AllowCreditSale { get; set; }
    public bool RequireCustomerForCredit { get; set; }

    public string? ReceiptHeader { get; set; }
    public string? ReceiptFooter { get; set; }
    public string? PrinterName { get; set; }
    public PrinterType PrinterType { get; set; }
    public int PrinterWidth { get; set; }

    public List<PosConfigPaymentMethodInputDto> AllowedPaymentMethods { get; set; } = new();
    public List<int> AllowedWarehouseIds { get; set; } = new();
}

public class UpdatePosConfigCommandHandler : IRequestHandler<UpdatePosConfigCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePosConfigCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePosConfigCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.PosConfigs
            .Include(c => c.Warehouses)
            .Include(c => c.PaymentMethods)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new Exception("نقطة البيع غير موجودة.");

        if (await _context.PosConfigs.AnyAsync(c => c.Code == request.Code && c.Id != request.Id, cancellationToken))
            throw new Exception("كود نقطة البيع موجود مسبقاً.");

        if (request.IsMaster && !entity.IsMaster)
        {
            var masters = await _context.PosConfigs.Where(c => c.IsMaster && c.Id != request.Id).ToListAsync(cancellationToken);
            foreach (var m in masters) m.IsMaster = false;
        }

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.IsActive = request.IsActive;
        entity.IsMaster = request.IsMaster;
        entity.BranchId = request.BranchId;
        entity.DefaultWarehouseId = request.DefaultWarehouseId;
        entity.AllowMultipleWarehouses = request.AllowMultipleWarehouses;
        entity.DefaultPriceListId = request.DefaultPriceListId;
        entity.CashPaymentMethodId = request.CashPaymentMethodId;
        entity.RevenueAccountId = request.RevenueAccountId;
        entity.CostOfGoodsAccountId = request.CostOfGoodsAccountId;
        entity.InventoryAccountId = request.InventoryAccountId;
        entity.TaxAccountId = request.TaxAccountId;
        entity.DiscountAccountId = request.DiscountAccountId;
        entity.CustomerReceivableAccountId = request.CustomerReceivableAccountId;
        entity.DefaultCustomerId = request.DefaultCustomerId;
        entity.SafeId = request.SafeId;
        entity.CostCenterId = request.CostCenterId;
        entity.EnableTax = request.EnableTax;
        entity.TaxRate = request.EnableTax ? request.TaxRate : 0m;
        entity.TaxInclusive = request.EnableTax && request.TaxInclusive;
        entity.RefundDaysLimit = request.RefundDaysLimit;
        entity.CashDropThreshold = request.CashDropThreshold;
        entity.AllowNegativeInventory = request.AllowNegativeInventory;
        entity.AllowCreditSale = request.AllowCreditSale;
        entity.RequireCustomerForCredit = request.RequireCustomerForCredit;
        entity.ReceiptHeader = request.ReceiptHeader;
        entity.ReceiptFooter = request.ReceiptFooter;
        entity.PrinterName = request.PrinterName;
        entity.PrinterType = request.PrinterType;
        entity.PrinterWidth = request.PrinterWidth;
        entity.UpdatedAt = DateTime.UtcNow;

        // Update warehouses mapping
        _context.PosConfigWarehouses.RemoveRange(entity.Warehouses);
        foreach (var whId in request.AllowedWarehouseIds)
        {
            entity.Warehouses.Add(new PosConfigWarehouse
            {
                WarehouseId = whId,
                IsDefault = whId == request.DefaultWarehouseId
            });
        }

        // Update payment methods mapping
        _context.PosConfigPaymentMethods.RemoveRange(entity.PaymentMethods);
        int order = 1;
        foreach (var pm in request.AllowedPaymentMethods)
        {
            entity.PaymentMethods.Add(new PosConfigPaymentMethod
            {
                PaymentMethodId = pm.PaymentMethodId,
                RequiresReference = pm.RequiresReference,
                BankId = pm.BankId,
                IsDefault = pm.PaymentMethodId == request.CashPaymentMethodId,
                SortOrder = order++
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
