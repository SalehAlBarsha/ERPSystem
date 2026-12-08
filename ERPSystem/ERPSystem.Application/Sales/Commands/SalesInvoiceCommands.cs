using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.Sales.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ERPSystem.Application.Sales.DTOs;
using ERPSystem.Domain.System.Entities;


namespace ERPSystem.Application.Sales.Commands;

public class SalesInvoiceLineInput
{
    public InvoiceLineType LineType { get; set; } = InvoiceLineType.Item;
    public int? ItemId { get; set; }
    public int? ItemSerialId { get; set; }
    public string? FreeTextDescription { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal TaxPercentage { get; set; } = 15m;
}

public class CreateSalesInvoiceCommand : IRequest<int>
{
    public int CustomerId { get; set; }
    public int BranchId { get; set; }
    public int WarehouseId { get; set; }
    public SalesInvoiceType InvoiceType { get; set; }
    public DateTime InvoiceDate { get; set; }
    public int? PriceListId { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal PaidAmount { get; set; }
    public int? GuarantorEmployeeId { get; set; }
    public string? GuarantorPinSignature { get; set; }
    public string? CustomerSignature { get; set; }
    public int? SourceQuoteId { get; set; }
    public string? Notes { get; set; }
    public List<SalesInvoiceLineInput> Lines { get; set; } = new();
    public List<SalesInvoicePaymentInput> Payments { get; set; } = new();
    public int? ModifiedFromInvoiceId { get; set; }
    
    // Installments Settings if type is Installment
    public int InstallmentMonths { get; set; } = 12;
}

public class CreateSalesInvoiceCommandHandler : IRequestHandler<CreateSalesInvoiceCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateSalesInvoiceCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        // 1. Validate customer
        var customer = await _context.Customers.FindAsync(new object[] { request.CustomerId }, cancellationToken)
            ?? throw new Exception("العميل غير موجود.");

        // 2. Fetch sales settings
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        var prefix = settings?.SalesInvoicePrefix ?? "SINV-";

        // 3. Auto-generate invoice number
        var todayStr = DateTime.Today.ToString("yyyyMMdd");
        var count = await _context.SalesInvoices.CountAsync(i => i.InvoiceNumber.StartsWith($"{prefix}{todayStr}"), cancellationToken);
        var invoiceNumber = $"{prefix}{todayStr}-{(count + 1):D3}";

        // 4. Calculate amounts
        decimal subTotal = 0;
        decimal discountAmount = request.DiscountAmount;

        var invoice = new SalesInvoice
        {
            InvoiceNumber = invoiceNumber,
            InvoiceDate = request.InvoiceDate,
            InvoiceType = request.InvoiceType,
            Status = SalesInvoiceStatus.Draft,
            CustomerId = request.CustomerId,
            BranchId = request.BranchId,
            WarehouseId = request.WarehouseId,
            PriceListId = request.PriceListId,
            GuarantorEmployeeId = request.GuarantorEmployeeId,
            GuarantorPinSignature = request.GuarantorPinSignature,
            CustomerSignature = request.CustomerSignature,
            SourceQuoteId = request.SourceQuoteId,
            ModifiedFromInvoiceId = request.ModifiedFromInvoiceId,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        // Determine tax rate dynamically based on Branch POS Config or global settings
        decimal taxRate = settings?.DefaultTaxRate ?? 15m;
        var posConfig = await _context.PosConfigs
            .FirstOrDefaultAsync(pc => pc.BranchId == request.BranchId && pc.IsActive, cancellationToken);
        if (posConfig != null)
        {
            taxRate = posConfig.TaxRate <= 1m ? posConfig.TaxRate * 100m : posConfig.TaxRate;
        }

        // Fetch items and balances to assign actual cost
        var itemIds = request.Lines
            .Where(l => l.LineType == InvoiceLineType.Item && l.ItemId.HasValue)
            .Select(l => l.ItemId!.Value)
            .Distinct()
            .ToList();

        var items = await _context.Items
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouseBalances = await _context.ItemWarehouseBalances
            .Where(wb => wb.WarehouseId == request.WarehouseId && itemIds.Contains(wb.ItemId))
            .ToDictionaryAsync(wb => wb.ItemId, cancellationToken);

        int orderIndex = 1;
        foreach (var input in request.Lines)
        {
            var lineTotal = input.Quantity * input.UnitPrice;
            var lineDiscount = lineTotal * (input.DiscountPercentage / 100);
            var finalLineTotal = lineTotal - lineDiscount;

            subTotal += lineTotal;

            decimal cost = 0;
            if (input.LineType == InvoiceLineType.Item && input.ItemId.HasValue)
            {
                var itemId = input.ItemId.Value;
                if (warehouseBalances.TryGetValue(itemId, out var bal) && bal.AverageCost > 0)
                {
                    cost = bal.AverageCost;
                }
                else if (items.TryGetValue(itemId, out var itm))
                {
                    cost = itm.CurrentCost;
                }
            }

            var lineTaxAmount = finalLineTotal * (taxRate / 100m);
            invoice.Lines.Add(new SalesInvoiceLine
            {
                LineType = input.LineType,
                ItemId = input.ItemId,
                ItemSerialId = input.ItemSerialId,
                FreeTextDescription = input.FreeTextDescription,
                Quantity = input.Quantity,
                UnitPrice = input.UnitPrice,
                DiscountPercentage = input.DiscountPercentage,
                DiscountAmount = lineDiscount,
                TaxPercentage = taxRate,
                TaxAmount = lineTaxAmount,
                LineTotal = finalLineTotal + lineTaxAmount,
                CostPrice = cost,
                LineOrder = orderIndex++
            });
        }

        // Apply global discount percentage if set
        if (request.DiscountPercentage > 0 && discountAmount == 0)
        {
            discountAmount = subTotal * (request.DiscountPercentage / 100);
        }

        invoice.SubTotal = subTotal;
        invoice.DiscountAmount = discountAmount;
        invoice.DiscountPercentage = subTotal > 0 ? (discountAmount / subTotal) * 100 : 0;
        
        var netTotal = subTotal - discountAmount;
        invoice.TaxAmount = netTotal * (taxRate / 100m);
        invoice.TotalAmount = netTotal + invoice.TaxAmount;
        invoice.PaidAmount = request.PaidAmount;
        invoice.RemainingAmount = invoice.TotalAmount - request.PaidAmount;

        // Map payments
        if (request.Payments != null)
        {
            foreach (var pInput in request.Payments)
            {
                invoice.Payments.Add(new SalesInvoicePayment
                {
                    PaymentMethodId = pInput.PaymentMethodId,
                    Amount = pInput.Amount,
                    Reference = pInput.Reference
                });
            }
        }

        // 5. Credit limit validation
        if (request.InvoiceType == SalesInvoiceType.CreditSale || request.InvoiceType == SalesInvoiceType.InstallmentSale)
        {
            if (customer.CreditLimit > 0 && (customer.Balance + invoice.RemainingAmount) > customer.CreditLimit)
            {
                throw new Exception($"لقد تجاوز العميل الحد الائتماني المسموح به. المتبقي المسموح به: {customer.CreditLimit - customer.Balance:N2} دينار.");
            }

            // Guarantor check
            if (request.InvoiceType == SalesInvoiceType.InstallmentSale && (settings?.RequireGuarantorForInstallments ?? true))
            {
                if (!request.GuarantorEmployeeId.HasValue)
                    throw new Exception("يجب تحديد موظف ضامن للأقساط.");

                var guarantor = await _context.Employees.FindAsync(new object[] { request.GuarantorEmployeeId.Value }, cancellationToken);
                if (guarantor == null || !guarantor.IsActive)
                    throw new Exception("الموظف الضامن غير موجود أو غير مفعل.");
            }
        }

        // 6. Generate Installments if installment type
        if (request.InvoiceType == SalesInvoiceType.InstallmentSale && invoice.RemainingAmount > 0)
        {
            int months = request.InstallmentMonths > 0 ? request.InstallmentMonths : 12;
            var installmentAmount = Math.Round(invoice.RemainingAmount / months, 4);
            var remainingDiff = invoice.RemainingAmount - (installmentAmount * months);

            for (int i = 1; i <= months; i++)
            {
                var amt = installmentAmount;
                if (i == months) amt += remainingDiff; // add rounding diff to last installment

                invoice.Installments.Add(new InstallmentSchedule
                {
                    InstallmentNumber = i,
                    DueDate = request.InvoiceDate.AddMonths(i),
                    Amount = amt,
                    PaidAmount = 0,
                    Status = InstallmentStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        // 7. Update Quote status if source exists
        if (request.SourceQuoteId.HasValue)
        {
            var quote = await _context.SalesQuotes.FindAsync(new object[] { request.SourceQuoteId.Value }, cancellationToken);
            if (quote != null)
            {
                quote.Status = QuoteStatus.ConvertedToInvoice;
                quote.UpdatedAt = DateTime.UtcNow;
            }
        }

        _context.SalesInvoices.Add(invoice);
        await _context.SaveChangesAsync(cancellationToken);
        return invoice.Id;
    }
}

// 2. Post Sales Invoice (Approving & Accounting Integration)
public class PostSalesInvoiceCommand : IRequest<bool>
{
    public int InvoiceId { get; set; }
    public int? CostCenterId { get; set; } // مركز التكلفة (إلزامي في حال تفعيل الإلزامية)
}

public class PostSalesInvoiceCommandHandler : IRequestHandler<PostSalesInvoiceCommand, bool>
{
    private readonly IERPDbContext _context;
    public PostSalesInvoiceCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(PostSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _context.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Branch)
            .Include(i => i.Lines).ThenInclude(l => l.Item).ThenInclude(it => it.Category)
            .Include(i => i.Lines).ThenInclude(l => l.ItemSerial)
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new Exception("الفاتورة غير موجودة.");

        if (invoice.Status != SalesInvoiceStatus.Draft)
            throw new Exception("الفاتورة ليست في حالة مسودة لتتمكن من ترحيلها.");

        // Validate cost center
        int? costCenterId = request.CostCenterId;
        if (!costCenterId.HasValue)
        {
            // Try fallback to branch cost center
            var branch = await _context.Branches.FindAsync(new object[] { invoice.BranchId }, cancellationToken);
            costCenterId = branch?.CostCenterId;
        }

        var invSettings = await _context.SystemSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        var requireCC = invSettings.GetValueOrDefault("InventoryRequireCostCenter") == "true";
        if (requireCC && !costCenterId.HasValue)
        {
            throw new Exception("يجب تحديد مركز التكلفة لترحيل هذه الفاتورة.");
        }

        // 1. Process Inventory Issue & Serial updates
        InventoryMovement? movementObj = null;
        var movementLines = new List<InventoryMovementLine>();
        int lineOrder = 1;
        var isReturn = invoice.InvoiceType == SalesInvoiceType.Return;

        foreach (var line in invoice.Lines)
        {
            if (line.LineType == InvoiceLineType.Item && line.ItemId.HasValue)
            {
                var item = line.Item!;

                if (item.TrackInventory)
                {
                    var balance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId.Value && b.WarehouseId == invoice.WarehouseId, cancellationToken);

                    if (balance == null)
                    {
                        var allowNegative = invSettings.GetValueOrDefault("AllowNegativeInventory") == "true";
                        if (!allowNegative && !isReturn)
                            throw new Exception($"رصيد الصنف {item.NameAr} غير متوفر في هذا المستودع.");

                        balance = new ItemWarehouseBalance
                        {
                            ItemId = line.ItemId.Value,
                            WarehouseId = invoice.WarehouseId,
                            Quantity = isReturn ? line.Quantity : -line.Quantity,
                            AverageCost = item.CurrentCost,
                            TotalValue = (isReturn ? line.Quantity : -line.Quantity) * item.CurrentCost
                        };
                        _context.ItemWarehouseBalances.Add(balance);
                    }
                    else
                    {
                        if (isReturn)
                        {
                            balance.Quantity += line.Quantity;
                        }
                        else
                        {
                            var allowNegative = invSettings.GetValueOrDefault("AllowNegativeInventory") == "true";
                            var available = balance.Quantity - balance.ReservedQuantity;
                            if (!allowNegative && available < line.Quantity)
                                throw new Exception($"رصيد الصنف {item.NameAr} غير كافٍ. المتاح: {available}، المطلوب: {line.Quantity}.");

                            balance.Quantity -= line.Quantity;
                        }
                        balance.TotalValue = balance.Quantity * balance.AverageCost;
                    }

                    // Handle Serials
                    var serialLinks = new List<InventoryMovementLineSerial>();
                    if (item.IsSerialTracked)
                    {
                        if (line.ItemSerialId.HasValue)
                        {
                            var serial = line.ItemSerial!;
                            if (isReturn)
                            {
                                serial.Status = ItemSerialStatus.Available;
                                serial.WarehouseId = invoice.WarehouseId;
                                serial.LastSalesInvoiceId = invoice.Id;
                            }
                            else
                            {
                                if (serial.Status != ItemSerialStatus.Available || serial.WarehouseId != invoice.WarehouseId)
                                    throw new Exception($"الرقم التسلسلي {serial.SerialNumber} غير متوفر في هذا المستودع.");

                                serial.Status = ItemSerialStatus.Issued;
                                serial.WarehouseId = null;
                                serial.LastSalesInvoiceId = invoice.Id;
                            }
                            serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                        }
                        else if (!isReturn)
                        {
                            // Fetch automatically (outgoing only)
                            int reqQty = (int)line.Quantity;
                            var serials = await _context.ItemSerials
                                .Where(s => s.ItemId == line.ItemId.Value && s.Status == ItemSerialStatus.Available && s.WarehouseId == invoice.WarehouseId)
                                .Take(reqQty)
                                .ToListAsync(cancellationToken);

                            if (serials.Count < reqQty)
                                throw new Exception($"لا توجد أرقام تسلسلية كافية متوفرة للصنف {item.NameAr}. المطلوب: {reqQty}، المتوفر: {serials.Count}.");

                            foreach (var s in serials)
                            {
                                s.Status = ItemSerialStatus.Issued;
                                s.WarehouseId = null;
                                s.LastSalesInvoiceId = invoice.Id;
                                serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = s });
                            }
                        }
                    }

                    decimal cost;
                    if (isReturn && invoice.ModifiedFromInvoiceId.HasValue)
                    {
                        var originalLine = await _context.SalesInvoices
                            .Where(i => i.Id == invoice.ModifiedFromInvoiceId.Value)
                            .SelectMany(i => i.Lines)
                            .FirstOrDefaultAsync(l => l.ItemId == line.ItemId.Value && l.ItemSerialId == line.ItemSerialId, cancellationToken);
                        
                        if (originalLine == null)
                        {
                            originalLine = await _context.SalesInvoices
                                .Where(i => i.Id == invoice.ModifiedFromInvoiceId.Value)
                                .SelectMany(i => i.Lines)
                                .FirstOrDefaultAsync(l => l.ItemId == line.ItemId.Value, cancellationToken);
                        }
                        
                        cost = originalLine?.CostPrice ?? item.CurrentCost;
                    }
                    else
                    {
                        cost = balance.AverageCost > 0 ? balance.AverageCost : item.CurrentCost;
                    }
                    line.CostPrice = cost;

                    movementLines.Add(new InventoryMovementLine
                    {
                        ItemId = line.ItemId.Value,
                        Quantity = line.Quantity,
                        UnitCost = cost,
                        TotalCost = line.Quantity * cost,
                        LineOrder = lineOrder++,
                        SerialLinks = serialLinks
                    });
                }
                else
                {
                    line.CostPrice = item.CurrentCost;
                }
            }
        }

        // Write Inventory Movement (GI or SR)
        if (movementLines.Any())
        {
            var movementCount = await _context.InventoryMovements.CountAsync(cancellationToken);
            movementObj = new InventoryMovement
            {
                MovementNumber = isReturn ? $"SLSR-{invoice.InvoiceNumber}" : $"SLGI-{invoice.InvoiceNumber}",
                MovementType = isReturn ? MovementType.SalesReturn : MovementType.GoodsIssue,
                Status = MovementStatus.Posted,
                MovementDate = invoice.InvoiceDate,
                Description = isReturn ? $"إذن مرتجع مبيعات تجارية - فاتورة رقم {invoice.InvoiceNumber}" : $"صرف مخزني لمبيعات تجارية - فاتورة رقم {invoice.InvoiceNumber}",
                Reference = invoice.InvoiceNumber,
                WarehouseId = invoice.WarehouseId,
                CreatedAt = DateTime.UtcNow,
                ApprovedAt = DateTime.UtcNow,
                ApprovedBy = "Commercial Sales",
                Lines = movementLines
            };
            _context.InventoryMovements.Add(movementObj);
        }

        // 2. Map Accounting Entries (Dynamic Posting Rules)
        var maxNumQuery = await _context.JournalEntries
            .Select(e => e.EntryNumber.Replace("JE-", ""))
            .ToListAsync(cancellationToken);
        int maxNum = maxNumQuery.Select(s => int.TryParse(s, out var n) ? n : 0).DefaultIfEmpty(0).Max();

        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, invoice.InvoiceDate, cancellationToken);

        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("العملة الأساسية للنظام غير محددة.");

        var split = settings?.SplitJournalEntries == true;

        var recogJE = new JournalEntry
        {
            EntryNumber = $"JE-{(++maxNum):D6}",
            EntryDate = invoice.InvoiceDate,
            Description = isReturn 
                ? $"قيد استحقاق مرتجع مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {invoice.Customer.NameAr}" 
                : $"قيد استحقاق مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {invoice.Customer.NameAr}",
            Reference = invoice.InvoiceNumber,
            Status = settings?.AutoPostJournalEntries == true ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
            PostedAt = settings?.AutoPostJournalEntries == true ? DateTime.UtcNow : null,
            PostedBy = settings?.AutoPostJournalEntries == true ? "Auto-Post (Sales)" : null,
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = baseCurrency.Id,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow
        };

        JournalEntry? costJE = null;
        if (split)
        {
            var hasTrackedInventory = invoice.Lines.Any(line => line.LineType == InvoiceLineType.Item && line.Item != null && line.Item.TrackInventory);
            if (hasTrackedInventory)
            {
                costJE = new JournalEntry
                {
                    EntryNumber = $"JE-{(++maxNum):D6}",
                    EntryDate = invoice.InvoiceDate,
                    Description = isReturn 
                        ? $"قيد تكلفة مرتجع مبيعات الفاتورة {invoice.InvoiceNumber}" 
                        : $"قيد تكلفة مبيعات الفاتورة {invoice.InvoiceNumber}",
                    Reference = invoice.InvoiceNumber,
                    Status = settings?.AutoPostJournalEntries == true ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                    PostedAt = settings?.AutoPostJournalEntries == true ? DateTime.UtcNow : null,
                    PostedBy = settings?.AutoPostJournalEntries == true ? "Auto-Post (Sales)" : null,
                    FiscalPeriodId = fiscalPeriod.Id,
                    CurrencyId = baseCurrency.Id,
                    ExchangeRate = 1m,
                    CreatedAt = DateTime.UtcNow
                };
                _context.JournalEntries.Add(costJE);
            }
        }
        else
        {
            costJE = recogJE;
        }

        JournalEntry? payJE = null;
        if (split)
        {
            if (invoice.PaidAmount > 0)
            {
                payJE = new JournalEntry
                {
                    EntryNumber = $"JE-{(++maxNum):D6}",
                    EntryDate = invoice.InvoiceDate,
                    Description = isReturn 
                        ? $"قيد سداد مرتجع الفاتورة {invoice.InvoiceNumber} للعميل {invoice.Customer.NameAr}" 
                        : $"قيد سداد الفاتورة {invoice.InvoiceNumber} للعميل {invoice.Customer.NameAr}",
                    Reference = invoice.InvoiceNumber,
                    Status = settings?.AutoPostJournalEntries == true ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                    PostedAt = settings?.AutoPostJournalEntries == true ? DateTime.UtcNow : null,
                    PostedBy = settings?.AutoPostJournalEntries == true ? "Auto-Post (Sales)" : null,
                    FiscalPeriodId = fiscalPeriod.Id,
                    CurrencyId = baseCurrency.Id,
                    ExchangeRate = 1m,
                    CreatedAt = DateTime.UtcNow
                };
                _context.JournalEntries.Add(payJE);
            }
        }
        else
        {
            payJE = recogJE;
        }

        int recogOrder = 1;
        int costOrder = 1;
        int payOrder = 1;

        // Debit/Credit Customer Account
        var customerAccountId = invoice.Customer.AccountId;
        if (customerAccountId == null || customerAccountId == 0)
        {
            // Try branch CustomerReceivableAccountId
            if (invoice.Branch?.CustomerReceivableAccountId.HasValue == true && invoice.Branch.CustomerReceivableAccountId.Value > 0)
            {
                customerAccountId = invoice.Branch.CustomerReceivableAccountId.Value;
            }
            else
            {
                // Default Customer Receivable
                var defaultCustAccStr = invSettings.GetValueOrDefault("CustomerReceivableAccountId");
                if (int.TryParse(defaultCustAccStr, out var id) && id > 0)
                {
                    customerAccountId = id;
                }
                else
                {
                    throw new Exception("حساب ذمم العملاء الافتراضي غير محدد للزبون أو الفرع.");
                }
            }
        }

        // Recognition Entry: Debit Client (Credit Client for return)
        recogJE.Lines.Add(new JournalEntryLine
        {
            AccountId = (int)customerAccountId,
            DebitAmount = isReturn ? 0m : invoice.TotalAmount,
            CreditAmount = isReturn ? invoice.TotalAmount : 0m,
            BaseDebitAmount = isReturn ? 0m : invoice.TotalAmount,
            BaseCreditAmount = isReturn ? invoice.TotalAmount : 0m,
            Description = isReturn ? $"إثبات مرتجع الفاتورة {invoice.InvoiceNumber} للعميل {invoice.Customer.NameAr}" : $"إثبات مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {invoice.Customer.NameAr}",
            CostCenterId = costCenterId,
            CustomerId = invoice.CustomerId,
            LineOrder = recogOrder++
        });

        var postingRules = await _context.SalesPostingRules.AsNoTracking().ToListAsync(cancellationToken);

        // Debit Global Discount (Credit for return) when invoice has global discount
        if (invoice.DiscountAmount > 0)
        {
            int globalDiscountAccountId = 0;
            if (invoice.Lines.Any())
            {
                var firstLine = invoice.Lines.First();
                var firstRoute = GetAccountsRoute(postingRules, invoice.Branch, firstLine.ItemId, firstLine.Item?.CategoryId, invSettings);
                globalDiscountAccountId = firstRoute.DiscountAccountId;
            }
            if (globalDiscountAccountId <= 0)
            {
                globalDiscountAccountId = invoice.Branch?.DiscountAccountId ?? 0;
            }
            if (globalDiscountAccountId <= 0)
            {
                var discountAccStr = invSettings.GetValueOrDefault("DiscountAccountId") ?? invSettings.GetValueOrDefault("POSDiscountAccountId");
                int.TryParse(discountAccStr, out globalDiscountAccountId);
            }

            if (globalDiscountAccountId <= 0)
            {
                throw new Exception("حساب خصم المبيعات غير محدد في قواعد التوجيه أو إعدادات الفرع/النظام.");
            }

            recogJE.Lines.Add(new JournalEntryLine
            {
                AccountId = globalDiscountAccountId,
                DebitAmount = isReturn ? 0m : invoice.DiscountAmount,
                CreditAmount = isReturn ? invoice.DiscountAmount : 0m,
                BaseDebitAmount = isReturn ? 0m : invoice.DiscountAmount,
                BaseCreditAmount = isReturn ? invoice.DiscountAmount : 0m,
                Description = isReturn ? $"إلغاء خصم إجمالي الفاتورة {invoice.InvoiceNumber}" : $"خصم إجمالي الفاتورة {invoice.InvoiceNumber}",
                CostCenterId = costCenterId,
                LineOrder = recogOrder++
            });
        }

        // Credit Revenue & Tax lines (line by line routing) - reversed for Return
        decimal totalGoodsCost = 0m;
        var totalLineTax = invoice.Lines.Sum(l => l.TaxAmount);
        var lastTaxLine = invoice.Lines.LastOrDefault(l => l.TaxAmount > 0);
        decimal allocatedTax = 0m;

        foreach (var line in invoice.Lines)
        {
            var categoryId = line.Item?.CategoryId;
            var route = GetAccountsRoute(postingRules, invoice.Branch, line.ItemId, categoryId, invSettings);
            if (route.RevenueAccountId <= 0)
            {
                throw new Exception($"حساب إيرادات المبيعات غير محدد للصنف {line.Item?.NameAr ?? line.FreeTextDescription} أو الفرع {invoice.Branch?.NameAr}.");
            }

            var lineNetPrice = (line.Quantity * line.UnitPrice) - line.DiscountAmount;
            
            // Credit Revenue (Debit for return)
            recogJE.Lines.Add(new JournalEntryLine
            {
                AccountId = route.RevenueAccountId,
                DebitAmount = isReturn ? lineNetPrice : 0m,
                CreditAmount = isReturn ? 0m : lineNetPrice,
                BaseDebitAmount = isReturn ? lineNetPrice : 0m,
                BaseCreditAmount = isReturn ? 0m : lineNetPrice,
                Description = isReturn ? $"مرتجع بيع {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}" : $"إيراد بيع {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}",
                CostCenterId = costCenterId,
                LineOrder = recogOrder++
            });

            // Credit Tax (VAT) aligned with invoice.TaxAmount after global discount - reversed for Return
            if (line.TaxAmount > 0 && invoice.TaxAmount > 0)
            {
                if (route.TaxAccountId <= 0)
                {
                    throw new Exception($"حساب ضريبة المبيعات غير محدد للفرع {invoice.Branch?.NameAr}.");
                }
                decimal effectiveLineTax;
                if (ReferenceEquals(line, lastTaxLine))
                {
                    effectiveLineTax = invoice.TaxAmount - allocatedTax;
                }
                else
                {
                    effectiveLineTax = totalLineTax > 0
                        ? Math.Round(invoice.TaxAmount * (line.TaxAmount / totalLineTax), 4, MidpointRounding.AwayFromZero)
                        : line.TaxAmount;
                    allocatedTax += effectiveLineTax;
                }

                if (effectiveLineTax > 0)
                {
                    recogJE.Lines.Add(new JournalEntryLine
                    {
                        AccountId = route.TaxAccountId,
                        DebitAmount = isReturn ? effectiveLineTax : 0m,
                        CreditAmount = isReturn ? 0m : effectiveLineTax,
                        BaseDebitAmount = isReturn ? effectiveLineTax : 0m,
                        BaseCreditAmount = isReturn ? 0m : effectiveLineTax,
                        Description = isReturn ? $"مرتجع ضريبة مبيعات {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}" : $"ضريبة مبيعات {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}",
                        CostCenterId = costCenterId,
                        LineOrder = recogOrder++
                    });
                }
            }

            // Goods Issue (COGS vs Inventory) - reversed for Return
            if (line.LineType == InvoiceLineType.Item && line.Item != null && line.Item.TrackInventory)
            {
                var lineCost = line.CostPrice * line.Quantity;
                totalGoodsCost += lineCost;

                if (lineCost > 0)
                {
                    if (route.CostOfGoodsAccountId <= 0)
                    {
                        throw new Exception($"حساب تكلفة البضاعة المباعة غير محدد للصنف {line.Item?.NameAr} أو الفرع {invoice.Branch?.NameAr}.");
                    }
                    if (route.InventoryAccountId <= 0)
                    {
                        throw new Exception($"حساب المخزون غير محدد للصنف {line.Item?.NameAr} أو الفرع {invoice.Branch?.NameAr}.");
                    }
                    
                    if (costJE != null)
                    {
                        // Debit COGS (Credit COGS for return)
                        costJE.Lines.Add(new JournalEntryLine
                        {
                            AccountId = route.CostOfGoodsAccountId,
                            DebitAmount = isReturn ? 0m : lineCost,
                            CreditAmount = isReturn ? lineCost : 0m,
                            BaseDebitAmount = isReturn ? 0m : lineCost,
                            BaseCreditAmount = isReturn ? lineCost : 0m,
                            Description = isReturn ? $"عكس تكلفة مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}" : $"تكلفة مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}",
                            CostCenterId = costCenterId,
                            LineOrder = costOrder++
                        });

                        // Credit Inventory (Debit Inventory for return)
                        costJE.Lines.Add(new JournalEntryLine
                        {
                            AccountId = route.InventoryAccountId,
                            DebitAmount = isReturn ? lineCost : 0m,
                            CreditAmount = isReturn ? 0m : lineCost,
                            BaseDebitAmount = isReturn ? lineCost : 0m,
                            BaseCreditAmount = isReturn ? 0m : lineCost,
                            Description = isReturn ? $"إرجاع مخزني مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}" : $"صرف مخزني مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}",
                            CostCenterId = costCenterId,
                            LineOrder = costOrder++
                        });
                    }
                }
            }
        }

        // Payment Entry if PaidAmount > 0 (Reversed for return)
        if (invoice.PaidAmount > 0)
        {
            if (invoice.Payments != null && invoice.Payments.Any())
            {
                var todayVoucherStr = DateTime.Today.ToString("yyyyMMdd");
                var voucherPrefix = $"RV-{todayVoucherStr}-";
                var maxVoucherQuery = await _context.Vouchers
                    .Where(v => v.VoucherNumber.StartsWith(voucherPrefix))
                    .Select(v => v.VoucherNumber.Replace(voucherPrefix, ""))
                    .ToListAsync(cancellationToken);
                var nextVoucherSeq = maxVoucherQuery.Select(s => int.TryParse(s, out var n) ? n : 0).DefaultIfEmpty(0).Max();

                // Multi-payment split
                foreach (var payment in invoice.Payments)
                {
                    // Find payment method and its account
                    var method = await _context.PaymentMethods
                        .Include(m => m.Safe)
                        .Include(m => m.Bank)
                        .FirstOrDefaultAsync(m => m.Id == payment.PaymentMethodId, cancellationToken);

                    int paymentAccountId = 0;
                    if (method != null)
                    {
                        if (method.UseIntermediaryAccount && method.IntermediaryAccountId.HasValue)
                        {
                            paymentAccountId = method.IntermediaryAccountId.Value;
                        }
                        else if (method.AccountId.HasValue)
                        {
                            paymentAccountId = method.AccountId.Value;
                        }
                        else if (method.SafeId.HasValue && method.Safe != null)
                        {
                            paymentAccountId = method.Safe.AccountId;
                        }
                        else if (method.BankId.HasValue && method.Bank != null)
                        {
                            paymentAccountId = method.Bank.AccountId;
                        }
                    }

                    if (paymentAccountId == 0)
                    {
                        var generalSafe = await _context.Safes.FirstOrDefaultAsync(s => s.IsActive, cancellationToken);
                        if (generalSafe != null) paymentAccountId = generalSafe.AccountId;
                        else throw new Exception("حساب الخزينة الافتراضي غير محدد.");
                    }

                    var methodName = method?.NameAr ?? "طريقة سداد";
                    var referenceInfo = !string.IsNullOrEmpty(payment.Reference) ? $" - مرجع {payment.Reference}" : "";

                    if (payJE != null)
                    {
                        // Debit Safe/Bank (Credit for return)
                        payJE.Lines.Add(new JournalEntryLine
                        {
                            AccountId = paymentAccountId,
                            DebitAmount = isReturn ? 0m : payment.Amount,
                            CreditAmount = isReturn ? payment.Amount : 0m,
                            BaseDebitAmount = isReturn ? 0m : payment.Amount,
                            BaseCreditAmount = isReturn ? payment.Amount : 0m,
                            Description = isReturn ? $"رد سداد ({methodName}) للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}{referenceInfo}" : $"سداد ({methodName}) عند البيع - فاتورة {invoice.InvoiceNumber}{referenceInfo}",
                            CostCenterId = costCenterId,
                            LineOrder = payOrder++
                        });

                        // Credit Client (Debit for return)
                        payJE.Lines.Add(new JournalEntryLine
                        {
                            AccountId = (int)customerAccountId,
                            DebitAmount = isReturn ? payment.Amount : 0m,
                            CreditAmount = isReturn ? 0m : payment.Amount,
                            BaseDebitAmount = isReturn ? payment.Amount : 0m,
                            BaseCreditAmount = isReturn ? payment.Amount : 0m,
                            Description = isReturn ? $"رد سداد ({methodName}) للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}{referenceInfo}" : $"سداد ({methodName}) عند البيع - فاتورة {invoice.InvoiceNumber}{referenceInfo}",
                            CostCenterId = costCenterId,
                            CustomerId = invoice.CustomerId,
                            LineOrder = payOrder++
                        });
                    }

                    // Create Voucher for this payment (if it's not a return)
                    if (!isReturn)
                    {
                        nextVoucherSeq++;
                        var voucherNumber = $"{voucherPrefix}{nextVoucherSeq:D4}";
                        var voucher = new Voucher
                        {
                            VoucherNumber = voucherNumber,
                            VoucherType = VoucherType.Receipt,
                            VoucherDate = invoice.InvoiceDate,
                            TotalAmount = payment.Amount,
                            Description = $"سداد بموجب الفاتورة رقم {invoice.InvoiceNumber} - طريقة السداد: {methodName}",
                            Reference = invoice.InvoiceNumber,
                            PaymentMethod = method?.SafeId.HasValue == true ? PaymentMethod.Safe : PaymentMethod.Bank,
                            AccountId = paymentAccountId,
                            SafeId = method?.SafeId,
                            BankId = method?.BankId,
                            CheckNumber = payment.Reference,
                            JournalEntry = payJE,
                            CreatedAt = DateTime.UtcNow
                        };
                        voucher.Lines.Add(new VoucherLine
                        {
                            AccountId = (int)customerAccountId,
                            CustomerId = invoice.CustomerId,
                            Amount = payment.Amount,
                            Description = $"سداد الفاتورة رقم {invoice.InvoiceNumber}"
                        });
                        _context.Vouchers.Add(voucher);
                    }
                }
            }
            else
            {
                // Fallback to legacy single payment method (Cash)
                int paymentAccountId = 0;
                var cashMethod = await _context.PaymentMethods
                    .FirstOrDefaultAsync(m => m.Type == PaymentMethodType.Cash && m.IsActive, cancellationToken);
                
                if (cashMethod != null)
                {
                    if (cashMethod.UseIntermediaryAccount && cashMethod.IntermediaryAccountId.HasValue)
                    {
                        paymentAccountId = cashMethod.IntermediaryAccountId.Value;
                    }
                    else if (cashMethod.AccountId.HasValue)
                    {
                        paymentAccountId = cashMethod.AccountId.Value;
                    }
                    else if (cashMethod.SafeId.HasValue)
                    {
                        var safe = await _context.Safes.FindAsync(new object[] { cashMethod.SafeId.Value }, cancellationToken);
                        if (safe != null) paymentAccountId = safe.AccountId;
                    }
                }

                if (paymentAccountId == 0)
                {
                    var generalSafe = await _context.Safes.FirstOrDefaultAsync(s => s.IsActive, cancellationToken);
                    if (generalSafe != null) paymentAccountId = generalSafe.AccountId;
                    else throw new Exception("حساب الخزينة الافتراضي غير محدد.");
                }

                if (payJE != null)
                {
                    // Debit Cash/Safe (Credit for return)
                    payJE.Lines.Add(new JournalEntryLine
                    {
                        AccountId = paymentAccountId,
                        DebitAmount = isReturn ? 0m : invoice.PaidAmount,
                        CreditAmount = isReturn ? invoice.PaidAmount : 0m,
                        BaseDebitAmount = isReturn ? 0m : invoice.PaidAmount,
                        BaseCreditAmount = isReturn ? invoice.PaidAmount : 0m,
                        Description = isReturn ? $"رد نقدية للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}" : $"سداد نقدي عند البيع - فاتورة {invoice.InvoiceNumber}",
                        CostCenterId = costCenterId,
                        LineOrder = payOrder++
                    });

                    // Credit Client (Debit for return)
                    payJE.Lines.Add(new JournalEntryLine
                    {
                        AccountId = (int)customerAccountId,
                        DebitAmount = isReturn ? invoice.PaidAmount : 0m,
                        CreditAmount = isReturn ? 0m : invoice.PaidAmount,
                        BaseDebitAmount = isReturn ? invoice.PaidAmount : 0m,
                        BaseCreditAmount = isReturn ? invoice.PaidAmount : 0m,
                        Description = isReturn ? $"رد نقدية للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}" : $"سداد نقدي عند البيع - فاتورة {invoice.InvoiceNumber}",
                        CostCenterId = costCenterId,
                        CustomerId = invoice.CustomerId,
                        LineOrder = payOrder++
                    });
                }

                // Create Voucher for this payment (if it's not a return)
                if (!isReturn)
                {
                    var todayVoucherStr = DateTime.Today.ToString("yyyyMMdd");
                    var voucherPrefix = $"RV-{todayVoucherStr}-";
                    var maxVoucherQuery = await _context.Vouchers
                        .Where(v => v.VoucherNumber.StartsWith(voucherPrefix))
                        .Select(v => v.VoucherNumber.Replace(voucherPrefix, ""))
                        .ToListAsync(cancellationToken);
                    var nextVoucherSeq = maxVoucherQuery.Select(s => int.TryParse(s, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
                    var voucherNumber = $"{voucherPrefix}{nextVoucherSeq:D4}";
                    var voucher = new Voucher
                    {
                        VoucherNumber = voucherNumber,
                        VoucherType = VoucherType.Receipt,
                        VoucherDate = invoice.InvoiceDate,
                        TotalAmount = invoice.PaidAmount,
                        Description = $"سداد نقدي بموجب الفاتورة رقم {invoice.InvoiceNumber}",
                        Reference = invoice.InvoiceNumber,
                        PaymentMethod = PaymentMethod.Safe,
                        AccountId = paymentAccountId,
                        SafeId = cashMethod?.SafeId,
                        JournalEntry = payJE,
                        CreatedAt = DateTime.UtcNow
                    };
                    voucher.Lines.Add(new VoucherLine
                    {
                        AccountId = (int)customerAccountId,
                        CustomerId = invoice.CustomerId,
                        Amount = invoice.PaidAmount,
                        Description = $"سداد الفاتورة رقم {invoice.InvoiceNumber}"
                    });
                    _context.Vouchers.Add(voucher);
                }
            }
        }

        // Add Ledger entry
        _context.CustomerLedgers.Add(new CustomerLedger
        {
            CustomerId = invoice.CustomerId,
            TransactionDate = invoice.InvoiceDate,
            TransactionType = isReturn ? "Return" : "Invoice",
            ReferenceNumber = invoice.InvoiceNumber,
            ReferenceId = invoice.Id,
            Debit = isReturn ? invoice.PaidAmount : invoice.TotalAmount,
            Credit = isReturn ? invoice.TotalAmount : invoice.PaidAmount,
            RunningBalance = isReturn ? invoice.Customer.Balance - invoice.RemainingAmount : invoice.Customer.Balance + invoice.RemainingAmount,
            Notes = isReturn ? $"مرتجع مبيعات تجارية {invoice.InvoiceNumber}" : $"فاتورة مبيعات {invoice.InvoiceNumber}",
            CreatedAt = DateTime.UtcNow
        });

        // 3. Save draft entry & Update status
        _context.JournalEntries.Add(recogJE);
        invoice.JournalEntry = recogJE;
        if (movementObj != null)
        {
            movementObj.JournalEntry = costJE;
        }
        if (isReturn)
        {
            invoice.Customer.Balance -= invoice.RemainingAmount;
        }
        else
        {
            invoice.Customer.Balance += invoice.RemainingAmount;
        }
        invoice.Status = SalesInvoiceStatus.Approved;
        invoice.UpdatedAt = DateTime.UtcNow;await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private class AccountsRoute
    {
        public int RevenueAccountId { get; set; }
        public int CostOfGoodsAccountId { get; set; }
        public int InventoryAccountId { get; set; }
        public int TaxAccountId { get; set; }
        public int DiscountAccountId { get; set; }
    }

    private AccountsRoute GetAccountsRoute(
        List<SalesPostingRule> rules, Branch? branch, int? itemId, int? categoryId, 
        Dictionary<string, string> systemSettings)
    {
        int? branchId = branch?.Id;

        // 1. Branch + Item
        var rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemId == itemId && itemId.HasValue);
        if (rule != null) return Map(rule);

        // 2. Item only
        rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemId == itemId && itemId.HasValue);
        if (rule != null) return Map(rule);

        // 3. Branch + Category
        rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemCategoryId == categoryId && categoryId.HasValue);
        if (rule != null) return Map(rule);

        // 4. Category only
        rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemCategoryId == categoryId && categoryId.HasValue);
        if (rule != null) return Map(rule);

        // 5. Branch only
        rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemId == null && r.ItemCategoryId == null);
        if (rule != null) return Map(rule);

        // 6. Global default rule
        rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemId == null && r.ItemCategoryId == null);
        if (rule != null) return Map(rule);

        // Fallbacks from Branch defaults
        int revenueId = branch?.RevenueAccountId ?? 0;
        int cogsId = branch?.CostOfGoodsAccountId ?? 0;
        int invId = branch?.InventoryAccountId ?? 0;
        int taxId = branch?.TaxAccountId ?? 0;

        int discountId = branch?.DiscountAccountId ?? 0;

        // Fallbacks from SystemSettings
        if (revenueId == 0)
            revenueId = ParseInt(systemSettings.GetValueOrDefault("POSRevenueAccountId") ?? systemSettings.GetValueOrDefault("RevenueAccountId"));
        if (cogsId == 0)
            cogsId = ParseInt(systemSettings.GetValueOrDefault("COGSAccountId"));
        if (invId == 0)
            invId = ParseInt(systemSettings.GetValueOrDefault("InventoryAccountId"));
        if (taxId == 0)
            taxId = ParseInt(systemSettings.GetValueOrDefault("POSTaxAccountId") ?? systemSettings.GetValueOrDefault("TaxAccountId"));
        if (discountId == 0)
            discountId = ParseInt(systemSettings.GetValueOrDefault("DiscountAccountId") ?? systemSettings.GetValueOrDefault("POSDiscountAccountId"));

        return new AccountsRoute
        {
            RevenueAccountId = revenueId,
            CostOfGoodsAccountId = cogsId,
            InventoryAccountId = invId,
            TaxAccountId = taxId,
            DiscountAccountId = discountId
        };
    }

    private AccountsRoute Map(SalesPostingRule rule)
    {
        return new AccountsRoute
        {
            RevenueAccountId = rule.RevenueAccountId,
            CostOfGoodsAccountId = rule.CostOfGoodsAccountId,
            InventoryAccountId = rule.InventoryAccountId,
            TaxAccountId = rule.TaxAccountId ?? rule.RevenueAccountId, // fallback if tax not configured
            DiscountAccountId = rule.DiscountAccountId ?? 0
        };
    }

    private int ParseInt(string? value)
    {
        if (int.TryParse(value, out var res)) return res;
        // Fallback to absolute standard accounts (just in case)
        return 0;
    }
}

// 3. Cancel/Reverse Invoice Command
public class CancelSalesInvoiceCommand : IRequest<bool>
{
    public int InvoiceId { get; set; }
}

public class CancelSalesInvoiceCommandHandler : IRequestHandler<CancelSalesInvoiceCommand, bool>
{
    private readonly IERPDbContext _context;
    public CancelSalesInvoiceCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(CancelSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _context.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Lines).ThenInclude(l => l.Item)
            .Include(i => i.Lines).ThenInclude(l => l.ItemSerial)
            .Include(i => i.JournalEntry).ThenInclude(e => e.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new Exception("الفاتورة غير موجودة.");

        if (invoice.Status != SalesInvoiceStatus.Approved)
            throw new Exception("لا يمكن إلغاء فاتورة إلا إذا كانت في حالة مرحلة.");

        // 1. Revert Inventory balances
        foreach (var line in invoice.Lines)
        {
            if (line.LineType == InvoiceLineType.Item && line.ItemId.HasValue && line.Item!.TrackInventory)
            {
                var balance = await _context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == line.ItemId.Value && b.WarehouseId == invoice.WarehouseId, cancellationToken);
                
                if (balance != null)
                {
                    balance.Quantity += line.Quantity;
                    balance.TotalValue = balance.Quantity * balance.AverageCost;
                }

                if (line.ItemSerialId.HasValue)
                {
                    var serial = line.ItemSerial!;
                    serial.Status = ItemSerialStatus.Available;
                    serial.WarehouseId = invoice.WarehouseId;
                    serial.LastSalesInvoiceId = null;
                }
            }
        }

        // Cancel linked inventory movement
        var linkedMovement = await _context.InventoryMovements
            .FirstOrDefaultAsync(m => m.Reference == invoice.InvoiceNumber, cancellationToken);
        if (linkedMovement != null)
        {
            linkedMovement.Status = MovementStatus.Cancelled;
        }

        // 2. Generate reverse journal entry (Storno)
        bool isCancelledReturn = invoice.InvoiceType == SalesInvoiceType.Return;
        if (invoice.JournalEntry != null)
        {
            var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
            var cancelPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, DateTime.Today, cancellationToken);
            bool postReversal = invoice.JournalEntry.Status == JournalEntryStatus.Posted;

            var reverseEntry = new JournalEntry
            {
                EntryNumber = jeNumber,
                EntryDate = DateTime.Today,
                Description = $"قيد عكسي لإلغاء الفاتورة رقم {invoice.InvoiceNumber}",
                Reference = $"{invoice.InvoiceNumber}-CANCEL",
                Status = postReversal ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                PostedAt = postReversal ? DateTime.UtcNow : null,
                PostedBy = postReversal ? "Auto-Reversal (Sales)" : null,
                FiscalPeriodId = cancelPeriod.Id,
                CurrencyId = invoice.JournalEntry.CurrencyId,
                ExchangeRate = invoice.JournalEntry.ExchangeRate,
                CreatedAt = DateTime.UtcNow
            };

            int order = 1;
            foreach (var line in invoice.JournalEntry.Lines)
            {
                reverseEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = line.AccountId,
                    DebitAmount = line.CreditAmount,
                    CreditAmount = line.DebitAmount,
                    BaseDebitAmount = line.BaseCreditAmount,
                    BaseCreditAmount = line.BaseDebitAmount,
                    Description = $"إلغاء أثر قيد {invoice.JournalEntry.EntryNumber}",
                    CostCenterId = line.CostCenterId,
                    CustomerId = line.CustomerId,
                    VendorId = line.VendorId,
                    LineOrder = order++
                });
            }

            _context.JournalEntries.Add(reverseEntry);
        }

        // Revert Customer balance respecting normal vs return invoice
        if (isCancelledReturn)
            invoice.Customer.Balance += invoice.RemainingAmount;
        else
            invoice.Customer.Balance -= invoice.RemainingAmount;

        // Add ledger entry
        _context.CustomerLedgers.Add(new CustomerLedger
        {
            CustomerId = invoice.CustomerId,
            TransactionDate = DateTime.Today,
            TransactionType = "Refund",
            ReferenceNumber = $"{invoice.InvoiceNumber}-CANCEL",
            ReferenceId = invoice.Id,
            Debit = isCancelledReturn ? invoice.TotalAmount : invoice.PaidAmount,
            Credit = isCancelledReturn ? invoice.PaidAmount : invoice.TotalAmount,
            RunningBalance = invoice.Customer.Balance,
            Notes = $"إلغاء فاتورة المبيعات {invoice.InvoiceNumber}",
            CreatedAt = DateTime.UtcNow
        });

        invoice.Status = SalesInvoiceStatus.Cancelled;
        invoice.UpdatedAt = DateTime.UtcNow;

        // Check if settings require CancelAndRecreate (duplicate as draft)
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings?.CorrectionMethod == InvoiceCorrectionMethod.CancelAndRecreate)
        {
            var baseRevNumber = $"{invoice.InvoiceNumber}-REV";
            var existingRevCount = await _context.SalesInvoices
                .AsNoTracking()
                .CountAsync(i => i.InvoiceNumber == baseRevNumber || i.InvoiceNumber.StartsWith(baseRevNumber + "-"), cancellationToken);
            var revInvoiceNumber = existingRevCount == 0
                ? baseRevNumber
                : $"{baseRevNumber}-{existingRevCount + 1}";

            var newInvoice = new SalesInvoice
            {
                InvoiceNumber = revInvoiceNumber,
                InvoiceDate = DateTime.Today,
                InvoiceType = invoice.InvoiceType,
                Status = SalesInvoiceStatus.Draft,
                CustomerId = invoice.CustomerId,
                BranchId = invoice.BranchId,
                WarehouseId = invoice.WarehouseId,
                PriceListId = invoice.PriceListId,
                SubTotal = invoice.SubTotal,
                DiscountAmount = invoice.DiscountAmount,
                DiscountPercentage = invoice.DiscountPercentage,
                TaxAmount = invoice.TaxAmount,
                TotalAmount = invoice.TotalAmount,
                PaidAmount = invoice.PaidAmount,
                RemainingAmount = invoice.RemainingAmount,
                GuarantorEmployeeId = invoice.GuarantorEmployeeId,
                SourceQuoteId = invoice.SourceQuoteId,
                ModifiedFromInvoiceId = invoice.Id,
                Notes = $"فاتورة بديلة معدلة للفاتورة الملغاة {invoice.InvoiceNumber}",
                CreatedAt = DateTime.UtcNow
            };

            foreach (var line in invoice.Lines)
            {
                newInvoice.Lines.Add(new SalesInvoiceLine
                {
                    LineType = line.LineType,
                    ItemId = line.ItemId,
                    FreeTextDescription = line.FreeTextDescription,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    DiscountPercentage = line.DiscountPercentage,
                    DiscountAmount = line.DiscountAmount,
                    TaxPercentage = line.TaxPercentage,
                    TaxAmount = line.TaxAmount,
                    LineTotal = line.LineTotal,
                    LineOrder = line.LineOrder
                });
            }

            _context.SalesInvoices.Add(newInvoice);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// 4. Update Sales Invoice Command (For Draft editing)
public class UpdateSalesInvoiceCommand : IRequest<bool>
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int BranchId { get; set; }
    public int WarehouseId { get; set; }
    public DateTime InvoiceDate { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? Notes { get; set; }
    public List<SalesInvoiceLineInput> Lines { get; set; } = new();
    public List<SalesInvoicePaymentInput> Payments { get; set; } = new();
}

public class UpdateSalesInvoiceCommandHandler : IRequestHandler<UpdateSalesInvoiceCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSalesInvoiceCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSalesInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _context.SalesInvoices
            .Include(i => i.Customer)
            .Include(i => i.Branch)
            .Include(i => i.Lines).ThenInclude(l => l.Item).ThenInclude(it => it.Category)
            .Include(i => i.Lines).ThenInclude(l => l.ItemSerial)
            .Include(i => i.Payments)
            .Include(i => i.JournalEntry).ThenInclude(je => je.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new Exception("المستند غير موجود.");

        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        var isApproved = invoice.Status == SalesInvoiceStatus.Approved;

        if (invoice.Status != SalesInvoiceStatus.Draft &&
            !(isApproved && settings?.CorrectionMethod == InvoiceCorrectionMethod.ModifyDirectly))
        {
            throw new Exception("لا يمكن تعديل المستند في حالته الحالية.");
        }

        var isReturn = invoice.InvoiceType == SalesInvoiceType.Return;
        InventoryMovement? linkedMovement = null;

        if (isApproved)
        {
            // 1. Revert old stock changes
            foreach (var line in invoice.Lines)
            {
                if (line.LineType == InvoiceLineType.Item && line.ItemId.HasValue && line.Item != null && line.Item.TrackInventory)
                {
                    var balance = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == line.ItemId.Value && b.WarehouseId == invoice.WarehouseId, cancellationToken);
                    
                    if (balance != null)
                    {
                        if (isReturn)
                        {
                            balance.Quantity -= line.Quantity;
                        }
                        else
                        {
                            balance.Quantity += line.Quantity;
                        }
                        balance.TotalValue = balance.Quantity * balance.AverageCost;
                    }

                    if (line.ItemSerialId.HasValue)
                    {
                        var serial = line.ItemSerial ?? await _context.ItemSerials.FindAsync(new object[] { line.ItemSerialId.Value }, cancellationToken);
                        if (serial != null)
                        {
                            if (isReturn)
                            {
                                serial.Status = ItemSerialStatus.Issued;
                                serial.WarehouseId = null;
                                serial.LastSalesInvoiceId = null;
                            }
                            else
                            {
                                serial.Status = ItemSerialStatus.Available;
                                serial.WarehouseId = invoice.WarehouseId;
                                serial.LastSalesInvoiceId = null;
                            }
                        }
                    }
                }
            }

            // 2. Fetch linked movement and delete its lines/serials
            linkedMovement = await _context.InventoryMovements
                .Include(m => m.Lines).ThenInclude(l => l.SerialLinks)
                .FirstOrDefaultAsync(m => m.Reference == invoice.InvoiceNumber, cancellationToken);

            if (linkedMovement != null)
            {
                var serialLinksToDelete = linkedMovement.Lines.SelectMany(l => l.SerialLinks).ToList();
                if (serialLinksToDelete.Any())
                {
                    _context.InventoryMovementLineSerials.RemoveRange(serialLinksToDelete);
                }
                _context.InventoryMovementLines.RemoveRange(linkedMovement.Lines);
                linkedMovement.Lines.Clear();
            }

            // 3. Clear old payment vouchers
            var oldVouchers = await _context.Vouchers
                .Include(v => v.Lines)
                .Where(v => v.Reference == invoice.InvoiceNumber && v.VoucherType == VoucherType.Receipt)
                .ToListAsync(cancellationToken);
            
            foreach (var v in oldVouchers)
            {
                _context.VoucherLines.RemoveRange(v.Lines);
            }
            _context.Vouchers.RemoveRange(oldVouchers);

            // 4. Clear old customer ledger entries
            var oldLedgers = await _context.CustomerLedgers
                .Where(cl => cl.ReferenceId == invoice.Id && cl.ReferenceNumber == invoice.InvoiceNumber)
                .ToListAsync(cancellationToken);
            if (oldLedgers.Any())
            {
                _context.CustomerLedgers.RemoveRange(oldLedgers);
            }

            // 5. Revert old customer balance
            if (isReturn)
            {
                invoice.Customer.Balance += invoice.RemainingAmount;
            }
            else
            {
                invoice.Customer.Balance -= invoice.RemainingAmount;
            }

            // 6. Clear old journal entry lines
            if (invoice.JournalEntry != null)
            {
                _context.JournalEntryLines.RemoveRange(invoice.JournalEntry.Lines);
                invoice.JournalEntry.Lines.Clear();
            }
        }

        invoice.InvoiceDate = request.InvoiceDate;
        invoice.BranchId = request.BranchId;
        invoice.WarehouseId = request.WarehouseId;
        invoice.Notes = request.Notes;

        Customer newCustomer = invoice.Customer;
        if (invoice.CustomerId != request.CustomerId)
        {
            newCustomer = await _context.Customers.FindAsync(new object[] { request.CustomerId }, cancellationToken)
                ?? throw new Exception("العميل الجديد غير موجود.");
            invoice.Customer = newCustomer;
            invoice.CustomerId = request.CustomerId;
        }

        // Clear existing lines
        _context.SalesInvoiceLines.RemoveRange(invoice.Lines);
        invoice.Lines.Clear();

        // Clear existing payments
        _context.SalesInvoicePayments.RemoveRange(invoice.Payments);
        invoice.Payments.Clear();

        // Fetch items and balances to assign actual cost
        var itemIds = request.Lines
            .Where(l => l.LineType == InvoiceLineType.Item && l.ItemId.HasValue)
            .Select(l => l.ItemId!.Value)
            .Distinct()
            .ToList();

        var items = await _context.Items
            .Include(i => i.Category)
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouseBalances = await _context.ItemWarehouseBalances
            .Where(wb => wb.WarehouseId == request.WarehouseId && itemIds.Contains(wb.ItemId))
            .ToDictionaryAsync(wb => wb.ItemId, cancellationToken);

        // Fetch sales settings and POS config for tax rate
        decimal taxRate = settings?.DefaultTaxRate ?? 15m;
        var posConfig = await _context.PosConfigs
            .FirstOrDefaultAsync(pc => pc.BranchId == request.BranchId && pc.IsActive, cancellationToken);
        if (posConfig != null)
        {
            taxRate = posConfig.TaxRate <= 1m ? posConfig.TaxRate * 100m : posConfig.TaxRate;
        }

        var invSettings = await _context.SystemSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        var rules = await _context.SalesPostingRules.ToListAsync(cancellationToken);
        var movementLines = new List<InventoryMovementLine>();
        int moveLineOrder = 1;

        decimal subTotal = 0;
        int orderIndex = 1;
        foreach (var input in request.Lines)
        {
            var lineTotal = input.Quantity * input.UnitPrice;
            var lineDiscount = lineTotal * (input.DiscountPercentage / 100);
            var finalLineTotal = lineTotal - lineDiscount;

            subTotal += lineTotal;

            decimal cost = 0;
            Item? item = null;
            ItemWarehouseBalance? balance = null;

            if (input.LineType == InvoiceLineType.Item && input.ItemId.HasValue)
            {
                var itemId = input.ItemId.Value;
                items.TryGetValue(itemId, out item);
                warehouseBalances.TryGetValue(itemId, out balance);
            }

            ItemSerial? matchedSerial = null;
            if (isApproved && item != null)
            {
                if (item.TrackInventory)
                {
                    if (balance == null)
                    {
                        var allowNegative = invSettings.GetValueOrDefault("AllowNegativeInventory") == "true";
                        if (!allowNegative && !isReturn)
                            throw new Exception($"رصيد الصنف {item.NameAr} غير متوفر في هذا المستودع.");

                        balance = new ItemWarehouseBalance
                        {
                            ItemId = item.Id,
                            WarehouseId = invoice.WarehouseId,
                            Quantity = isReturn ? input.Quantity : -input.Quantity,
                            AverageCost = item.CurrentCost,
                            TotalValue = (isReturn ? input.Quantity : -input.Quantity) * item.CurrentCost
                        };
                        _context.ItemWarehouseBalances.Add(balance);
                        warehouseBalances[item.Id] = balance;
                    }
                    else
                    {
                        if (isReturn)
                        {
                            balance.Quantity += input.Quantity;
                        }
                        else
                        {
                            var allowNegative = invSettings.GetValueOrDefault("AllowNegativeInventory") == "true";
                            var available = balance.Quantity - balance.ReservedQuantity;
                            if (!allowNegative && available < input.Quantity)
                                throw new Exception($"رصيد الصنف {item.NameAr} غير كافٍ. المتاح: {available}، المطلوب: {input.Quantity}.");

                            balance.Quantity -= input.Quantity;
                        }
                        balance.TotalValue = balance.Quantity * balance.AverageCost;
                    }

                    // Handle Serials
                    var serialLinks = new List<InventoryMovementLineSerial>();
                    if (item.IsSerialTracked)
                    {
                        if (input.ItemSerialId.HasValue)
                        {
                            var serial = await _context.ItemSerials.FindAsync(new object[] { input.ItemSerialId.Value }, cancellationToken);
                            if (serial == null)
                                throw new Exception($"الرقم التسلسلي المحدد غير موجود.");

                            if (isReturn)
                            {
                                serial.Status = ItemSerialStatus.Available;
                                serial.WarehouseId = invoice.WarehouseId;
                                serial.LastSalesInvoiceId = invoice.Id;
                            }
                            else
                            {
                                if (serial.Status != ItemSerialStatus.Available || serial.WarehouseId != invoice.WarehouseId)
                                    throw new Exception($"الرقم التسلسلي {serial.SerialNumber} غير متوفر في هذا المستودع.");

                                serial.Status = ItemSerialStatus.Issued;
                                serial.WarehouseId = null;
                                serial.LastSalesInvoiceId = invoice.Id;
                            }
                            matchedSerial = serial;
                            serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = serial });
                        }
                        else if (!isReturn)
                        {
                            int reqQty = (int)input.Quantity;
                            var serials = await _context.ItemSerials
                                .Where(s => s.ItemId == item.Id && s.Status == ItemSerialStatus.Available && s.WarehouseId == invoice.WarehouseId)
                                .Take(reqQty)
                                .ToListAsync(cancellationToken);

                            if (serials.Count < reqQty)
                                throw new Exception($"لا توجد أرقام تسلسلية كافية متوفرة للصنف {item.NameAr}. المطلوب: {reqQty}، المتوفر: {serials.Count}.");

                            foreach (var s in serials)
                            {
                                s.Status = ItemSerialStatus.Issued;
                                s.WarehouseId = null;
                                s.LastSalesInvoiceId = invoice.Id;
                                serialLinks.Add(new InventoryMovementLineSerial { ItemSerial = s });
                            }
                            if (serials.Any())
                            {
                                matchedSerial = serials.First();
                            }
                        }
                    }

                    if (isReturn && invoice.ModifiedFromInvoiceId.HasValue)
                    {
                        var originalLine = await _context.SalesInvoices
                            .Where(i => i.Id == invoice.ModifiedFromInvoiceId.Value)
                            .SelectMany(i => i.Lines)
                            .FirstOrDefaultAsync(l => l.ItemId == item.Id && l.ItemSerialId == input.ItemSerialId, cancellationToken);
                        
                        if (originalLine == null)
                        {
                            originalLine = await _context.SalesInvoices
                                .Where(i => i.Id == invoice.ModifiedFromInvoiceId.Value)
                                .SelectMany(i => i.Lines)
                                .FirstOrDefaultAsync(l => l.ItemId == item.Id, cancellationToken);
                        }
                        
                        cost = originalLine?.CostPrice ?? item.CurrentCost;
                    }
                    else
                    {
                        cost = balance.AverageCost > 0 ? balance.AverageCost : item.CurrentCost;
                    }

                    movementLines.Add(new InventoryMovementLine
                    {
                        ItemId = item.Id,
                        Quantity = input.Quantity,
                        UnitCost = cost,
                        TotalCost = input.Quantity * cost,
                        LineOrder = moveLineOrder++,
                        SerialLinks = serialLinks
                    });
                }
                else
                {
                    cost = item.CurrentCost;
                }
            }
            else
            {
                if (item != null)
                {
                    if (balance != null && balance.AverageCost > 0)
                    {
                        cost = balance.AverageCost;
                    }
                    else
                    {
                        cost = item.CurrentCost;
                    }
                }
            }

            var lineTaxAmount = finalLineTotal * (taxRate / 100m);
            var newLine = new SalesInvoiceLine
            {
                LineType = input.LineType,
                ItemId = input.ItemId,
                ItemSerialId = matchedSerial?.Id ?? input.ItemSerialId,
                FreeTextDescription = input.FreeTextDescription,
                Quantity = input.Quantity,
                UnitPrice = input.UnitPrice,
                DiscountPercentage = input.DiscountPercentage,
                DiscountAmount = lineDiscount,
                TaxPercentage = taxRate,
                TaxAmount = lineTaxAmount,
                LineTotal = finalLineTotal + lineTaxAmount,
                CostPrice = cost,
                LineOrder = orderIndex++,
                Item = item
            };
            invoice.Lines.Add(newLine);
        }

        var totalLineDiscount = invoice.Lines.Sum(l => l.DiscountAmount);
        var globalDiscount = request.DiscountAmount;
        invoice.SubTotal = subTotal;
        invoice.DiscountAmount = globalDiscount;
        invoice.DiscountPercentage = (subTotal - totalLineDiscount) > 0 ? (globalDiscount / (subTotal - totalLineDiscount)) * 100 : 0;

        var netTotal = subTotal - totalLineDiscount - globalDiscount;
        invoice.TaxAmount = netTotal * (taxRate / 100m);
        invoice.TotalAmount = netTotal + invoice.TaxAmount;
        invoice.PaidAmount = request.PaidAmount;
        invoice.RemainingAmount = invoice.TotalAmount - request.PaidAmount;

        // Map payments
        if (request.Payments != null)
        {
            foreach (var pInput in request.Payments)
            {
                invoice.Payments.Add(new SalesInvoicePayment
                {
                    PaymentMethodId = pInput.PaymentMethodId,
                    Amount = pInput.Amount,
                    Reference = pInput.Reference
                });
            }
        }

        invoice.UpdatedAt = DateTime.UtcNow;

        if (isApproved)
        {
            // Update customer balance
            if (isReturn)
            {
                newCustomer.Balance -= invoice.RemainingAmount;
            }
            else
            {
                newCustomer.Balance += invoice.RemainingAmount;
            }

            // Update Inventory Movement
            if (movementLines.Any())
            {
                if (linkedMovement == null)
                {
                    linkedMovement = new InventoryMovement
                    {
                        MovementNumber = isReturn ? $"SLSR-{invoice.InvoiceNumber}" : $"SLGI-{invoice.InvoiceNumber}",
                        MovementType = isReturn ? MovementType.SalesReturn : MovementType.GoodsIssue,
                        Status = MovementStatus.Posted,
                        MovementDate = invoice.InvoiceDate,
                        Description = isReturn 
                            ? $"إذن مرتجع مبيعات تجارية - فاتورة رقم {invoice.InvoiceNumber}" 
                            : $"صرف مخزني لمبيعات تجارية - فاتورة رقم {invoice.InvoiceNumber}",
                        Reference = invoice.InvoiceNumber,
                        WarehouseId = invoice.WarehouseId,
                        CreatedAt = DateTime.UtcNow,
                        ApprovedAt = DateTime.UtcNow,
                        ApprovedBy = "Commercial Sales",
                        JournalEntry = invoice.JournalEntry
                    };
                    _context.InventoryMovements.Add(linkedMovement);
                }
                else
                {
                    linkedMovement.WarehouseId = invoice.WarehouseId;
                    linkedMovement.MovementDate = invoice.InvoiceDate;
                    linkedMovement.Description = isReturn 
                        ? $"إذن مرتجع مبيعات تجارية - فاتورة رقم {invoice.InvoiceNumber}" 
                        : $"صرف مخزني لمبيعات تجارية - فاتورة رقم {invoice.InvoiceNumber}";
                    linkedMovement.Status = MovementStatus.Posted;
                }
                linkedMovement.Lines = movementLines;
            }
            else if (linkedMovement != null)
            {
                _context.InventoryMovements.Remove(linkedMovement);
            }

            // Rebuild Journal Entries (using SplitJournalEntries setting if enabled)
            {
                var branch = invoice.Branch;
                if (invoice.BranchId != request.BranchId)
                {
                    branch = await _context.Branches.FindAsync(new object[] { request.BranchId }, cancellationToken);
                }
                int? costCenterId = branch?.CostCenterId;

                var customerAccountId = newCustomer.AccountId;
                if (customerAccountId == null || customerAccountId == 0)
                {
                    if (branch?.CustomerReceivableAccountId.HasValue == true && branch.CustomerReceivableAccountId.Value > 0)
                    {
                        customerAccountId = branch.CustomerReceivableAccountId.Value;
                    }
                    else
                    {
                        var defaultCustAccStr = invSettings.GetValueOrDefault("CustomerReceivableAccountId");
                        if (int.TryParse(defaultCustAccStr, out var id) && id > 0)
                        {
                            customerAccountId = id;
                        }
                        else
                        {
                            throw new Exception("حساب ذمم العملاء الافتراضي غير محدد للزبون أو الفرع.");
                        }
                    }
                }

                var fiscalPeriod = await _context.FiscalPeriods
                    .FirstOrDefaultAsync(p => p.StartDate <= invoice.InvoiceDate && p.EndDate >= invoice.InvoiceDate && !p.IsClosed, cancellationToken)
                    ?? throw new Exception("الفترة المالية المقابلة لتاريخ الفاتورة مغلقة أو غير معرفة.");

                var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
                    ?? throw new Exception("العملة الأساسية للنظام غير محددة.");

                var maxNumQuery = await _context.JournalEntries
                    .Select(e => e.EntryNumber.Replace("JE-", ""))
                    .ToListAsync(cancellationToken);
                int maxNum = maxNumQuery.Select(s => int.TryParse(s, out var n) ? n : 0).DefaultIfEmpty(0).Max();

                var split = settings?.SplitJournalEntries == true;

                if (invoice.JournalEntry == null)
                {
                    invoice.JournalEntry = new JournalEntry
                    {
                        EntryNumber = $"JE-{(++maxNum):D6}",
                        EntryDate = invoice.InvoiceDate,
                        Description = isReturn 
                            ? $"قيد استحقاق مرتجع مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}" 
                            : $"قيد استحقاق مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}",
                        Reference = invoice.InvoiceNumber,
                        Status = settings?.AutoPostJournalEntries == true ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                        PostedAt = settings?.AutoPostJournalEntries == true ? DateTime.UtcNow : null,
                        PostedBy = settings?.AutoPostJournalEntries == true ? "Auto-Post (Sales)" : null,
                        FiscalPeriodId = fiscalPeriod.Id,
                        CurrencyId = baseCurrency.Id,
                        ExchangeRate = 1m,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.JournalEntries.Add(invoice.JournalEntry);
                }
                else
                {
                    invoice.JournalEntry.EntryDate = invoice.InvoiceDate;
                    invoice.JournalEntry.FiscalPeriodId = fiscalPeriod.Id;
                    invoice.JournalEntry.Description = isReturn 
                        ? $"قيد استحقاق مرتجع مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}" 
                        : $"قيد استحقاق مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}";

                    if (settings?.AutoPostJournalEntries == true && invoice.JournalEntry.Status != JournalEntryStatus.Posted)
                    {
                        invoice.JournalEntry.Status = JournalEntryStatus.Posted;
                        invoice.JournalEntry.PostedAt = DateTime.UtcNow;
                        invoice.JournalEntry.PostedBy = "Auto-Post (Sales)";
                    }
                }

                JournalEntry recogJE = invoice.JournalEntry;

                JournalEntry? costJE = null;
                if (split)
                {
                    if (movementLines.Any())
                    {
                        costJE = new JournalEntry
                        {
                            EntryNumber = $"JE-{(++maxNum):D6}",
                            EntryDate = invoice.InvoiceDate,
                            Description = isReturn 
                                ? $"قيد تكلفة مرتجع مبيعات الفاتورة {invoice.InvoiceNumber}" 
                                : $"قيد تكلفة مبيعات الفاتورة {invoice.InvoiceNumber}",
                            Reference = invoice.InvoiceNumber,
                            Status = settings?.AutoPostJournalEntries == true ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                            PostedAt = settings?.AutoPostJournalEntries == true ? DateTime.UtcNow : null,
                            PostedBy = settings?.AutoPostJournalEntries == true ? "Auto-Post (Sales)" : null,
                            FiscalPeriodId = fiscalPeriod.Id,
                            CurrencyId = baseCurrency.Id,
                            ExchangeRate = 1m,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.JournalEntries.Add(costJE);
                    }
                }
                else
                {
                    costJE = recogJE;
                }

                JournalEntry? payJE = null;
                if (split)
                {
                    if (invoice.PaidAmount > 0)
                    {
                        payJE = new JournalEntry
                        {
                            EntryNumber = $"JE-{(++maxNum):D6}",
                            EntryDate = invoice.InvoiceDate,
                            Description = isReturn 
                                ? $"قيد سداد مرتجع الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}" 
                                : $"قيد سداد الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}",
                            Reference = invoice.InvoiceNumber,
                            Status = settings?.AutoPostJournalEntries == true ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                            PostedAt = settings?.AutoPostJournalEntries == true ? DateTime.UtcNow : null,
                            PostedBy = settings?.AutoPostJournalEntries == true ? "Auto-Post (Sales)" : null,
                            FiscalPeriodId = fiscalPeriod.Id,
                            CurrencyId = baseCurrency.Id,
                            ExchangeRate = 1m,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.JournalEntries.Add(payJE);
                    }
                }
                else
                {
                    payJE = recogJE;
                }

                int recogOrder = 1;
                int costOrder = 1;
                int payOrder = 1;

                recogJE.Lines.Add(new JournalEntryLine
                {
                    AccountId = (int)customerAccountId,
                    DebitAmount = isReturn ? 0m : invoice.TotalAmount,
                    CreditAmount = isReturn ? invoice.TotalAmount : 0m,
                    BaseDebitAmount = isReturn ? 0m : invoice.TotalAmount,
                    BaseCreditAmount = isReturn ? invoice.TotalAmount : 0m,
                    Description = isReturn 
                        ? $"إثبات مرتجع الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}" 
                        : $"إثبات مبيعات الفاتورة {invoice.InvoiceNumber} للعميل {newCustomer.NameAr}",
                    CostCenterId = costCenterId,
                    CustomerId = invoice.CustomerId,
                    LineOrder = recogOrder++
                });

                // Debit Global Discount (Credit for return)
                if (invoice.DiscountAmount > 0)
                {
                    int globalDiscountAccountId = 0;
                    if (invoice.Lines.Any())
                    {
                        var firstLine = invoice.Lines.First();
                        var firstRoute = GetAccountsRoute(rules, branch, firstLine.ItemId, firstLine.Item?.CategoryId, invSettings);
                        globalDiscountAccountId = firstRoute.DiscountAccountId;
                    }
                    if (globalDiscountAccountId <= 0)
                    {
                        globalDiscountAccountId = branch?.DiscountAccountId ?? 0;
                    }
                    if (globalDiscountAccountId <= 0)
                    {
                        var discountAccStr = invSettings.GetValueOrDefault("DiscountAccountId") ?? invSettings.GetValueOrDefault("POSDiscountAccountId");
                        int.TryParse(discountAccStr, out globalDiscountAccountId);
                    }

                    if (globalDiscountAccountId <= 0)
                    {
                        throw new Exception("حساب خصم المبيعات غير محدد في قواعد التوجيه أو إعدادات الفرع/النظام.");
                    }

                    recogJE.Lines.Add(new JournalEntryLine
                    {
                        AccountId = globalDiscountAccountId,
                        DebitAmount = isReturn ? 0m : invoice.DiscountAmount,
                        CreditAmount = isReturn ? invoice.DiscountAmount : 0m,
                        BaseDebitAmount = isReturn ? 0m : invoice.DiscountAmount,
                        BaseCreditAmount = isReturn ? invoice.DiscountAmount : 0m,
                        Description = isReturn ? $"إلغاء خصم إجمالي الفاتورة {invoice.InvoiceNumber}" : $"خصم إجمالي الفاتورة {invoice.InvoiceNumber}",
                        CostCenterId = costCenterId,
                        LineOrder = recogOrder++
                    });
                }

                var totalLineTaxUpd = invoice.Lines.Sum(l => l.TaxAmount);
                var lastTaxLineUpd = invoice.Lines.LastOrDefault(l => l.TaxAmount > 0);
                decimal allocatedTaxUpd = 0m;

                foreach (var line in invoice.Lines)
                {
                    var categoryId = line.Item?.CategoryId;
                    var route = GetAccountsRoute(rules, branch, line.ItemId, categoryId, invSettings);
                    if (route.RevenueAccountId <= 0)
                    {
                        throw new Exception($"حساب إيرادات المبيعات غير محدد للصنف {line.Item?.NameAr ?? line.FreeTextDescription} أو الفرع {branch?.NameAr}.");
                    }

                    var lineNetPrice = (line.Quantity * line.UnitPrice) - line.DiscountAmount;

                    recogJE.Lines.Add(new JournalEntryLine
                    {
                        AccountId = route.RevenueAccountId,
                        DebitAmount = isReturn ? lineNetPrice : 0m,
                        CreditAmount = isReturn ? 0m : lineNetPrice,
                        BaseDebitAmount = isReturn ? lineNetPrice : 0m,
                        BaseCreditAmount = isReturn ? 0m : lineNetPrice,
                        Description = isReturn 
                            ? $"مرتجع بيع {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}" 
                            : $"إيراد بيع {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}",
                        CostCenterId = costCenterId,
                        LineOrder = recogOrder++
                    });

                    if (line.TaxAmount > 0 && invoice.TaxAmount > 0)
                    {
                        if (route.TaxAccountId <= 0)
                        {
                            throw new Exception($"حساب ضريبة المبيعات غير محدد للفرع {branch?.NameAr}.");
                        }
                        decimal effectiveLineTax;
                        if (ReferenceEquals(line, lastTaxLineUpd))
                        {
                            effectiveLineTax = invoice.TaxAmount - allocatedTaxUpd;
                        }
                        else
                        {
                            effectiveLineTax = totalLineTaxUpd > 0
                                ? Math.Round(invoice.TaxAmount * (line.TaxAmount / totalLineTaxUpd), 4, MidpointRounding.AwayFromZero)
                                : line.TaxAmount;
                            allocatedTaxUpd += effectiveLineTax;
                        }

                        if (effectiveLineTax > 0)
                        {
                            recogJE.Lines.Add(new JournalEntryLine
                            {
                                AccountId = route.TaxAccountId,
                                DebitAmount = isReturn ? effectiveLineTax : 0m,
                                CreditAmount = isReturn ? 0m : effectiveLineTax,
                                BaseDebitAmount = isReturn ? effectiveLineTax : 0m,
                                BaseCreditAmount = isReturn ? 0m : effectiveLineTax,
                                Description = isReturn 
                                    ? $"مرتجع ضريبة مبيعات {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}" 
                                    : $"ضريبة مبيعات {line.Item?.NameAr ?? line.FreeTextDescription} - فاتورة {invoice.InvoiceNumber}",
                                CostCenterId = costCenterId,
                                LineOrder = recogOrder++
                            });
                        }
                    }

                    if (line.LineType == InvoiceLineType.Item && line.Item!.TrackInventory)
                    {
                        var lineCost = line.CostPrice * line.Quantity;

                        if (lineCost > 0 && costJE != null)
                        {
                            if (route.CostOfGoodsAccountId <= 0)
                            {
                                throw new Exception($"حساب تكلفة البضاعة المباعة غير محدد للصنف {line.Item?.NameAr} أو الفرع {branch?.NameAr}.");
                            }
                            if (route.InventoryAccountId <= 0)
                            {
                                throw new Exception($"حساب المخزون غير محدد للصنف {line.Item?.NameAr} أو الفرع {branch?.NameAr}.");
                            }

                            costJE.Lines.Add(new JournalEntryLine
                            {
                                AccountId = route.CostOfGoodsAccountId,
                                DebitAmount = isReturn ? 0m : lineCost,
                                CreditAmount = isReturn ? lineCost : 0m,
                                BaseDebitAmount = isReturn ? 0m : lineCost,
                                BaseCreditAmount = isReturn ? lineCost : 0m,
                                Description = isReturn 
                                    ? $"عكس تكلفة مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}" 
                                    : $"تكلفة مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}",
                                CostCenterId = costCenterId,
                                LineOrder = costOrder++
                            });

                            costJE.Lines.Add(new JournalEntryLine
                            {
                                AccountId = route.InventoryAccountId,
                                DebitAmount = isReturn ? lineCost : 0m,
                                CreditAmount = isReturn ? 0m : lineCost,
                                BaseDebitAmount = isReturn ? lineCost : 0m,
                                BaseCreditAmount = isReturn ? 0m : lineCost,
                                Description = isReturn 
                                    ? $"إرجاع مخزني مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}" 
                                    : $"صرف مخزني مبيعات {line.Item.NameAr} - فاتورة {invoice.InvoiceNumber}",
                                CostCenterId = costCenterId,
                                LineOrder = costOrder++
                            });
                        }
                    }
                }

                if (invoice.PaidAmount > 0 && payJE != null)
                {
                    if (invoice.Payments != null && invoice.Payments.Any())
                    {
                        var todayVoucherStr = DateTime.Today.ToString("yyyyMMdd");
                        var voucherPrefix = $"RV-{todayVoucherStr}-";
                        var maxVoucherQuery = await _context.Vouchers
                            .Where(v => v.VoucherNumber.StartsWith(voucherPrefix))
                            .Select(v => v.VoucherNumber.Replace(voucherPrefix, ""))
                            .ToListAsync(cancellationToken);
                        var nextVoucherSeq = maxVoucherQuery.Select(s => int.TryParse(s, out var n) ? n : 0).DefaultIfEmpty(0).Max();

                        foreach (var payment in invoice.Payments)
                        {
                            var method = await _context.PaymentMethods
                                .Include(m => m.Safe)
                                .Include(m => m.Bank)
                                .FirstOrDefaultAsync(m => m.Id == payment.PaymentMethodId, cancellationToken);

                            int paymentAccountId = 0;
                            if (method != null)
                            {
                                if (method.UseIntermediaryAccount && method.IntermediaryAccountId.HasValue)
                                {
                                    paymentAccountId = method.IntermediaryAccountId.Value;
                                }
                                else if (method.AccountId.HasValue)
                                {
                                    paymentAccountId = method.AccountId.Value;
                                }
                                else if (method.SafeId.HasValue && method.Safe != null)
                                {
                                    paymentAccountId = method.Safe.AccountId;
                                }
                                else if (method.BankId.HasValue && method.Bank != null)
                                {
                                    paymentAccountId = method.Bank.AccountId;
                                }
                            }

                            if (paymentAccountId == 0)
                            {
                                var generalSafe = await _context.Safes.FirstOrDefaultAsync(s => s.IsActive, cancellationToken);
                                if (generalSafe != null) paymentAccountId = generalSafe.AccountId;
                                else throw new Exception("حساب الخزينة الافتراضي غير محدد.");
                            }

                            var methodName = method?.NameAr ?? "طريقة سداد";
                            var referenceInfo = !string.IsNullOrEmpty(payment.Reference) ? $" - مرجع {payment.Reference}" : "";

                            payJE.Lines.Add(new JournalEntryLine
                            {
                                AccountId = paymentAccountId,
                                DebitAmount = isReturn ? 0m : payment.Amount,
                                CreditAmount = isReturn ? payment.Amount : 0m,
                                BaseDebitAmount = isReturn ? 0m : payment.Amount,
                                BaseCreditAmount = isReturn ? payment.Amount : 0m,
                                Description = isReturn 
                                    ? $"رد سداد ({methodName}) للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}{referenceInfo}" 
                                    : $"سداد ({methodName}) عند البيع - فاتورة {invoice.InvoiceNumber}{referenceInfo}",
                                CostCenterId = costCenterId,
                                LineOrder = payOrder++
                            });

                            payJE.Lines.Add(new JournalEntryLine
                            {
                                AccountId = (int)customerAccountId,
                                DebitAmount = isReturn ? payment.Amount : 0m,
                                CreditAmount = isReturn ? 0m : payment.Amount,
                                BaseDebitAmount = isReturn ? payment.Amount : 0m,
                                BaseCreditAmount = isReturn ? 0m : payment.Amount,
                                Description = isReturn 
                                    ? $"رد سداد ({methodName}) للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}{referenceInfo}" 
                                    : $"سداد ({methodName}) عند البيع - فاتورة {invoice.InvoiceNumber}{referenceInfo}",
                                CostCenterId = costCenterId,
                                CustomerId = invoice.CustomerId,
                                LineOrder = payOrder++
                            });

                            if (!isReturn)
                            {
                                nextVoucherSeq++;
                                var voucherNumber = $"{voucherPrefix}{nextVoucherSeq:D4}";
                                var voucher = new Voucher
                                {
                                    VoucherNumber = voucherNumber,
                                    VoucherType = VoucherType.Receipt,
                                    VoucherDate = invoice.InvoiceDate,
                                    TotalAmount = payment.Amount,
                                    Description = $"سداد بموجب الفاتورة رقم {invoice.InvoiceNumber} - طريقة السداد: {methodName}",
                                    Reference = invoice.InvoiceNumber,
                                    PaymentMethod = method?.SafeId.HasValue == true ? PaymentMethod.Safe : PaymentMethod.Bank,
                                    AccountId = paymentAccountId,
                                    SafeId = method?.SafeId,
                                    BankId = method?.BankId,
                                    CheckNumber = payment.Reference,
                                    JournalEntry = payJE,
                                    CreatedAt = DateTime.UtcNow
                                };
                                voucher.Lines.Add(new VoucherLine
                                {
                                    AccountId = (int)customerAccountId,
                                    CustomerId = invoice.CustomerId,
                                    Amount = payment.Amount,
                                    Description = $"سداد الفاتورة رقم {invoice.InvoiceNumber}"
                                });
                                _context.Vouchers.Add(voucher);
                            }
                        }
                    }
                    else
                    {
                        int paymentAccountId = 0;
                        var cashMethod = await _context.PaymentMethods
                            .FirstOrDefaultAsync(m => m.Type == PaymentMethodType.Cash && m.IsActive, cancellationToken);

                        if (cashMethod != null)
                        {
                            if (cashMethod.UseIntermediaryAccount && cashMethod.IntermediaryAccountId.HasValue)
                            {
                                paymentAccountId = cashMethod.IntermediaryAccountId.Value;
                            }
                            else if (cashMethod.AccountId.HasValue)
                            {
                                paymentAccountId = cashMethod.AccountId.Value;
                            }
                            else if (cashMethod.SafeId.HasValue)
                            {
                                var safe = await _context.Safes.FindAsync(new object[] { cashMethod.SafeId.Value }, cancellationToken);
                                if (safe != null) paymentAccountId = safe.AccountId;
                            }
                        }

                        if (paymentAccountId == 0)
                        {
                            var generalSafe = await _context.Safes.FirstOrDefaultAsync(s => s.IsActive, cancellationToken);
                            if (generalSafe != null) paymentAccountId = generalSafe.AccountId;
                            else throw new Exception("حساب الخزينة الافتراضي غير محدد.");
                        }

                        payJE.Lines.Add(new JournalEntryLine
                        {
                            AccountId = paymentAccountId,
                            DebitAmount = isReturn ? 0m : invoice.PaidAmount,
                            CreditAmount = isReturn ? invoice.PaidAmount : 0m,
                            BaseDebitAmount = isReturn ? 0m : invoice.PaidAmount,
                            BaseCreditAmount = isReturn ? invoice.PaidAmount : 0m,
                            Description = isReturn 
                                ? $"رد نقدية للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}" 
                                : $"سداد نقدي عند البيع - فاتورة {invoice.InvoiceNumber}",
                            CostCenterId = costCenterId,
                            LineOrder = payOrder++
                        });

                        payJE.Lines.Add(new JournalEntryLine
                        {
                            AccountId = (int)customerAccountId,
                            DebitAmount = isReturn ? invoice.PaidAmount : 0m,
                            CreditAmount = isReturn ? 0m : invoice.PaidAmount,
                            BaseDebitAmount = isReturn ? invoice.PaidAmount : 0m,
                            BaseCreditAmount = isReturn ? invoice.PaidAmount : 0m,
                            Description = isReturn 
                                ? $"رد نقدية للعميل عند المرتجع - فاتورة {invoice.InvoiceNumber}" 
                                : $"سداد نقدي عند البيع - فاتورة {invoice.InvoiceNumber}",
                            CostCenterId = costCenterId,
                            CustomerId = invoice.CustomerId,
                            LineOrder = payOrder++
                        });

                        if (!isReturn)
                        {
                            var todayVoucherStr = DateTime.Today.ToString("yyyyMMdd");
                            var voucherPrefix = $"RV-{todayVoucherStr}-";
                            var maxVoucherQuery = await _context.Vouchers
                                .Where(v => v.VoucherNumber.StartsWith(voucherPrefix))
                                .Select(v => v.VoucherNumber.Replace(voucherPrefix, ""))
                                .ToListAsync(cancellationToken);
                            var nextVoucherSeq = maxVoucherQuery.Select(s => int.TryParse(s, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
                            var voucherNumber = $"{voucherPrefix}{nextVoucherSeq:D4}";
                            var voucher = new Voucher
                            {
                                VoucherNumber = voucherNumber,
                                VoucherType = VoucherType.Receipt,
                                VoucherDate = invoice.InvoiceDate,
                                TotalAmount = invoice.PaidAmount,
                                Description = $"سداد نقدي بموجب الفاتورة رقم {invoice.InvoiceNumber}",
                                Reference = invoice.InvoiceNumber,
                                PaymentMethod = PaymentMethod.Safe,
                                AccountId = paymentAccountId,
                                SafeId = cashMethod?.SafeId,
                                JournalEntry = payJE,
                                CreatedAt = DateTime.UtcNow
                            };
                            voucher.Lines.Add(new VoucherLine
                            {
                                AccountId = (int)customerAccountId,
                                CustomerId = invoice.CustomerId,
                                Amount = invoice.PaidAmount,
                                Description = $"سداد الفاتورة رقم {invoice.InvoiceNumber}"
                            });
                            _context.Vouchers.Add(voucher);
                        }
                    }
                }

                if (linkedMovement != null)
                {
                    linkedMovement.JournalEntry = costJE;
                }
            }

            // Create new Customer Ledger Entry
            _context.CustomerLedgers.Add(new CustomerLedger
            {
                CustomerId = invoice.CustomerId,
                TransactionDate = invoice.InvoiceDate,
                TransactionType = isReturn ? "Return" : "Invoice",
                ReferenceNumber = invoice.InvoiceNumber,
                ReferenceId = invoice.Id,
                Debit = isReturn ? invoice.PaidAmount : invoice.TotalAmount,
                Credit = isReturn ? invoice.TotalAmount : invoice.PaidAmount,
                RunningBalance = newCustomer.Balance,
                Notes = isReturn 
                    ? $"مرتجع مبيعات تجارية {invoice.InvoiceNumber} (تعديل مباشر)" 
                    : $"فاتورة مبيعات {invoice.InvoiceNumber} (تعديل مباشر)",
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private class AccountsRoute
    {
        public int RevenueAccountId { get; set; }
        public int CostOfGoodsAccountId { get; set; }
        public int InventoryAccountId { get; set; }
        public int TaxAccountId { get; set; }
        public int DiscountAccountId { get; set; }
    }

    private AccountsRoute GetAccountsRoute(
        List<SalesPostingRule> rules,
        Branch? branch, int? itemId, int? categoryId, 
        Dictionary<string, string> systemSettings)
    {
        int? branchId = branch?.Id;

        // 1. Branch + Item
        var rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemId == itemId && itemId.HasValue);
        if (rule != null) return Map(rule);

        // 2. Item only
        rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemId == itemId && itemId.HasValue);
        if (rule != null) return Map(rule);

        // 3. Branch + Category
        rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemCategoryId == categoryId && categoryId.HasValue);
        if (rule != null) return Map(rule);

        // 4. Category only
        rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemCategoryId == categoryId && categoryId.HasValue);
        if (rule != null) return Map(rule);

        // 5. Branch only
        rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemId == null && r.ItemCategoryId == null);
        if (rule != null) return Map(rule);

        // 6. Global default rule
        rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemId == null && r.ItemCategoryId == null);
        if (rule != null) return Map(rule);

        // Fallbacks from Branch defaults
        int revenueId = branch?.RevenueAccountId ?? 0;
        int cogsId = branch?.CostOfGoodsAccountId ?? 0;
        int invId = branch?.InventoryAccountId ?? 0;
        int taxId = branch?.TaxAccountId ?? 0;
        int discountId = branch?.DiscountAccountId ?? 0;

        // Fallbacks from SystemSettings
        if (revenueId == 0)
            revenueId = ParseInt(systemSettings.GetValueOrDefault("POSRevenueAccountId") ?? systemSettings.GetValueOrDefault("RevenueAccountId"));
        if (cogsId == 0)
            cogsId = ParseInt(systemSettings.GetValueOrDefault("COGSAccountId"));
        if (invId == 0)
            invId = ParseInt(systemSettings.GetValueOrDefault("InventoryAccountId"));
        if (taxId == 0)
            taxId = ParseInt(systemSettings.GetValueOrDefault("POSTaxAccountId") ?? systemSettings.GetValueOrDefault("TaxAccountId"));
        if (discountId == 0)
            discountId = ParseInt(systemSettings.GetValueOrDefault("DiscountAccountId") ?? systemSettings.GetValueOrDefault("POSDiscountAccountId"));

        return new AccountsRoute
        {
            RevenueAccountId = revenueId,
            CostOfGoodsAccountId = cogsId,
            InventoryAccountId = invId,
            TaxAccountId = taxId,
            DiscountAccountId = discountId
        };
    }

    private AccountsRoute Map(SalesPostingRule rule)
    {
        return new AccountsRoute
        {
            RevenueAccountId = rule.RevenueAccountId,
            CostOfGoodsAccountId = rule.CostOfGoodsAccountId,
            InventoryAccountId = rule.InventoryAccountId,
            TaxAccountId = rule.TaxAccountId ?? rule.RevenueAccountId, // fallback if tax not configured
            DiscountAccountId = rule.DiscountAccountId ?? 0
        };
    }

    private int ParseInt(string? value)
    {
        if (int.TryParse(value, out var res)) return res;
        return 0;
    }
}