using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Procurement.GoodsReceipts.Commands;

public class UpdateGoodsReceiptStatusCommand : IRequest<bool>
{
    public int Id { get; set; }
    public GoodsReceiptStatus NewStatus { get; set; }
}

public class UpdateGoodsReceiptStatusCommandHandler : IRequestHandler<UpdateGoodsReceiptStatusCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateGoodsReceiptStatusCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateGoodsReceiptStatusCommand request, CancellationToken cancellationToken)
    {
        var gr = await _context.GoodsReceipts
            .Include(g => g.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new Exception("محضر الاستلام غير موجود.");
        
        if (request.NewStatus == GoodsReceiptStatus.Confirmed && gr.Status == GoodsReceiptStatus.Draft)
        {
            if (gr.PurchaseOrderId.HasValue)
            {
                var po = await _context.PurchaseOrders
                    .Include(p => p.Lines)
                    .FirstOrDefaultAsync(p => p.Id == gr.PurchaseOrderId, cancellationToken);
                
                if (po != null)
                {
                    foreach(var line in gr.Lines)
                    {
                        var poLine = po.Lines.FirstOrDefault(l => l.ItemId == line.ItemId);
                        if(poLine != null)
                        {
                            poLine.ReceivedQuantity += line.ReceivedQuantity;
                        }
                    }
                }
            }

            // Update Stock Levels
            var warehouse = await _context.Warehouses
                .FirstOrDefaultAsync(w => w.Id == gr.WarehouseId, cancellationToken);

            foreach (var line in gr.Lines)
            {
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId && b.WarehouseId == gr.WarehouseId, cancellationToken);

                var item = await _context.Items.FirstOrDefaultAsync(i => i.Id == line.ItemId, cancellationToken);
                decimal cost = item?.CurrentCost ?? 0;

                if (balance == null)
                {
                    balance = new ERPSystem.Domain.Inventory.Entities.ItemWarehouseBalance
                    {
                        ItemId = line.ItemId,
                        WarehouseId = gr.WarehouseId,
                        Quantity = line.ReceivedQuantity,
                        AverageCost = cost,
                        TotalValue = line.ReceivedQuantity * cost
                    };
                    _context.ItemWarehouseBalances.Add(balance);
                }
                else
                {
                    decimal oldTotalValue = balance.TotalValue;
                    decimal oldQty = balance.Quantity;
                    decimal newQty = oldQty + line.ReceivedQuantity;

                    if (newQty > 0)
                    {
                        decimal addedValue = line.ReceivedQuantity * cost;
                        balance.Quantity = newQty;
                        balance.TotalValue = oldTotalValue + addedValue;
                        balance.AverageCost = balance.TotalValue / newQty;
                    }
                }
            }

            // Create InventoryMovement (Receipt)
            var movementCount = await _context.InventoryMovements.CountAsync(cancellationToken);
            string movementNum = $"IM-GR-{DateTime.Now:yyyyMMdd}-{(movementCount + 1):D4}";

            var movement = new ERPSystem.Domain.Inventory.Entities.InventoryMovement
            {
                MovementNumber = movementNum,
                MovementType = ERPSystem.Domain.Inventory.Enums.MovementType.GoodsReceipt,
                Status = ERPSystem.Domain.Inventory.Enums.MovementStatus.Approved,
                MovementDate = gr.ReceiptDate,
                WarehouseId = gr.WarehouseId,
                PurchaseOrderId = gr.PurchaseOrderId,
                VendorId = gr.VendorId,
                Description = $"حركة استلام مخزني تلقائية لمحضر الاستلام رقم {gr.ReceiptNumber}",
                Reference = gr.ReceiptNumber,
                ApprovedAt = DateTime.UtcNow,
                ApprovedBy = gr.ReceivedBy ?? "System",
                Lines = gr.Lines.Select(l => {
                    var currentCost = _context.Items.FirstOrDefault(i => i.Id == l.ItemId)?.CurrentCost ?? 0;
                    return new ERPSystem.Domain.Inventory.Entities.InventoryMovementLine
                    {
                        ItemId = l.ItemId,
                        Quantity = l.ReceivedQuantity,
                        UnitCost = currentCost,
                        TotalCost = l.ReceivedQuantity * currentCost,
                        Notes = l.Notes
                    };
                }).ToList()
            };
            _context.InventoryMovements.Add(movement);

            // Create draft Journal Entry
            int? inventoryAccountId = warehouse?.InventoryAccountId;
            if (!inventoryAccountId.HasValue)
            {
                var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == "DefaultInventoryAccountId", cancellationToken);
                if (setting != null && int.TryParse(setting.Value, out int defaultAccId))
                {
                    inventoryAccountId = defaultAccId;
                }
            }

            if (!inventoryAccountId.HasValue)
            {
                var assetAcc = await _context.Accounts
                    .FirstOrDefaultAsync(a => a.AccountType == ERPSystem.Domain.Accounting.Enums.AccountType.Asset && !a.IsSummary, cancellationToken);
                inventoryAccountId = assetAcc?.Id;
            }

            var vendor = await _context.Vendors.FirstOrDefaultAsync(v => v.Id == gr.VendorId, cancellationToken);
            int? vendorAccountId = vendor?.AccountId;
            if (!vendorAccountId.HasValue)
            {
                var liabilityAcc = await _context.Accounts
                    .FirstOrDefaultAsync(a => a.AccountType == ERPSystem.Domain.Accounting.Enums.AccountType.Liability && !a.IsSummary, cancellationToken);
                vendorAccountId = liabilityAcc?.Id;
            }

            if (inventoryAccountId.HasValue && vendorAccountId.HasValue)
            {
                decimal totalReceiptValue = 0;
                foreach (var line in gr.Lines)
                {
                    var item = await _context.Items.FirstOrDefaultAsync(i => i.Id == line.ItemId, cancellationToken);
                    totalReceiptValue += line.ReceivedQuantity * (item?.CurrentCost ?? 0);
                }

                if (totalReceiptValue > 0)
                {
                    var lastEntry = await _context.JournalEntries
                        .OrderByDescending(j => j.Id)
                        .FirstOrDefaultAsync(cancellationToken);

                    int nextNum = 1;
                    if (lastEntry != null && int.TryParse(lastEntry.EntryNumber.Replace("JE-", ""), out int parsed))
                        nextNum = parsed + 1;

                    var fiscalPeriod = await _context.FiscalPeriods.FirstOrDefaultAsync(cancellationToken);
                    var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);

                    if (fiscalPeriod != null && baseCurr != null)
                    {
                        var entry = new JournalEntry
                        {
                            EntryNumber = $"JE-{nextNum:D6}",
                            EntryDate = gr.ReceiptDate,
                            Description = $"قيد تلقائي لإثبات الاستلام المخزني - محضر رقم {gr.ReceiptNumber}",
                            Reference = gr.ReceiptNumber,
                            Status = JournalEntryStatus.Draft,
                            FiscalPeriodId = fiscalPeriod.Id,
                            CurrencyId = baseCurr.Id,
                            ExchangeRate = 1m,
                            CreatedAt = DateTime.UtcNow,
                            Lines = new List<JournalEntryLine>
                            {
                                new JournalEntryLine
                                {
                                    AccountId = inventoryAccountId.Value,
                                    DebitAmount = totalReceiptValue,
                                    CreditAmount = 0,
                                    BaseDebitAmount = totalReceiptValue,
                                    BaseCreditAmount = 0,
                                    Description = $"إيداع مخزني - محضر رقم {gr.ReceiptNumber}",
                                    LineOrder = 1
                                },
                                new JournalEntryLine
                                {
                                    AccountId = vendorAccountId.Value,
                                    DebitAmount = 0,
                                    CreditAmount = totalReceiptValue,
                                    BaseDebitAmount = 0,
                                    BaseCreditAmount = totalReceiptValue,
                                    Description = $"استحقاق للمورد {vendor?.NameAr} - محضر رقم {gr.ReceiptNumber}",
                                    LineOrder = 2,
                                    VendorId = gr.VendorId
                                }
                            }
                        };
                        _context.JournalEntries.Add(entry);
                    }
                }
            }
        }

        gr.Status = request.NewStatus;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
