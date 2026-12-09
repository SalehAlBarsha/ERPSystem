using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Common.Entities;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.Sales.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;

using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Infrastructure.Data;

public class ERPDbContext : DbContext, IERPDbContext
{
    private static readonly ConcurrentDictionary<string, (bool Enabled, DateTime ExpiresAtUtc)> _auditSettingCache = new();
    private string? _currentUserName;

    public ERPDbContext(DbContextOptions<ERPDbContext> options) : base(options)
    {
    }

    public void SetCurrentUser(string? userName)
    {
        _currentUserName = userName;
    }

    // Accounting DbSets
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<AccountingSettings> AccountingSettings => Set<AccountingSettings>();
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<FiscalYear> FiscalYears => Set<FiscalYear>();
    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<AccountingAttachment> AccountingAttachments => Set<AccountingAttachment>();
    public DbSet<VoucherLine> VoucherLines => Set<VoucherLine>();
    public DbSet<CostCenter> CostCenters => Set<CostCenter>();
    public DbSet<Safe> Safes => Set<Safe>();
    public DbSet<Bank> Banks => Set<Bank>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<VendorLedger> VendorLedgers => Set<VendorLedger>();
    public DbSet<FiscalYearOpeningBalance> FiscalYearOpeningBalances => Set<FiscalYearOpeningBalance>();
    public DbSet<VoucherAllocation> VoucherAllocations => Set<VoucherAllocation>();
    public DbSet<BankReconciliation> BankReconciliations => Set<BankReconciliation>();
    public DbSet<BankReconciliationLine> BankReconciliationLines => Set<BankReconciliationLine>();
    public DbSet<FixedAssetCategory> FixedAssetCategories => Set<FixedAssetCategory>();
    public DbSet<FixedAsset> FixedAssets => Set<FixedAsset>();
    public DbSet<AssetDepreciationEntry> AssetDepreciationEntries => Set<AssetDepreciationEntry>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<BudgetLine> BudgetLines => Set<BudgetLine>();
    public DbSet<RecurringJournalTemplate> RecurringJournalTemplates => Set<RecurringJournalTemplate>();
    public DbSet<RecurringJournalTemplateLine> RecurringJournalTemplateLines => Set<RecurringJournalTemplateLine>();
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines => Set<PurchaseInvoiceLine>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<AttendancePolicy> AttendancePolicies => Set<AttendancePolicy>();
    public DbSet<Payroll> Payrolls => Set<Payroll>();
    public DbSet<PayrollLine> PayrollLines => Set<PayrollLine>();
    public DbSet<EmployeeDocument> EmployeeDocuments => Set<EmployeeDocument>();
    public DbSet<EmployeeAsset> EmployeeAssets => Set<EmployeeAsset>();
    public DbSet<LeaveAllocation> LeaveAllocations => Set<LeaveAllocation>();
    public DbSet<AttendanceCorrection> AttendanceCorrections => Set<AttendanceCorrection>();
    public DbSet<BiometricDevice> BiometricDevices => Set<BiometricDevice>();
    public DbSet<EmployeePositionHistory> EmployeePositionHistories => Set<EmployeePositionHistory>();
    
    // RLS DbSets
    public DbSet<UserBank> UserBanks => Set<UserBank>();
    public DbSet<UserSafe> UserSafes => Set<UserSafe>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
    public DbSet<UserCustomer> UserCustomers => Set<UserCustomer>();
    public DbSet<UserVendor> UserVendors => Set<UserVendor>();
    
    // Category DbSets
    public DbSet<CustomerCategory> CustomerCategories => Set<CustomerCategory>();
    public DbSet<VendorCategory> VendorCategories => Set<VendorCategory>();
    public DbSet<UserCustomerCategory> UserCustomerCategories => Set<UserCustomerCategory>();
    public DbSet<UserVendorCategory> UserVendorCategories => Set<UserVendorCategory>();

    // Inventory DbSets
    public DbSet<ItemCategory> ItemCategories => Set<ItemCategory>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<InventoryMovementLine> InventoryMovementLines => Set<InventoryMovementLine>();
    public DbSet<ItemWarehouseBalance> ItemWarehouseBalances => Set<ItemWarehouseBalance>();
    public DbSet<UserWarehouse> UserWarehouses => Set<UserWarehouse>();
    public DbSet<ItemBarcode> ItemBarcodes => Set<ItemBarcode>();
    public DbSet<ItemBatch> ItemBatches => Set<ItemBatch>();
    public DbSet<ItemBatchBalance> ItemBatchBalances => Set<ItemBatchBalance>();
    public DbSet<ItemSerial> ItemSerials => Set<ItemSerial>();
    public DbSet<InventoryMovementLineSerial> InventoryMovementLineSerials => Set<InventoryMovementLineSerial>();
    public DbSet<PhysicalCount> PhysicalCounts => Set<PhysicalCount>();
    public DbSet<PhysicalCountLine> PhysicalCountLines => Set<PhysicalCountLine>();

    // PriceList DbSets
    public DbSet<PriceList> PriceLists => Set<PriceList>();
    public DbSet<PriceListItem> PriceListItems => Set<PriceListItem>();
    public DbSet<ItemComponent> ItemComponents => Set<ItemComponent>();
    public DbSet<PriceListItemComponent> PriceListItemComponents => Set<PriceListItemComponent>();

    // PaymentMethod DbSets
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();

    // POS DbSets
    public DbSet<PosConfig> PosConfigs => Set<PosConfig>();
    public DbSet<PosConfigWarehouse> PosConfigWarehouses => Set<PosConfigWarehouse>();
    public DbSet<PosConfigPaymentMethod> PosConfigPaymentMethods => Set<PosConfigPaymentMethod>();
    public DbSet<PosSession> PosSessions => Set<PosSession>();
    public DbSet<PosOrder> PosOrders => Set<PosOrder>();
    public DbSet<PosOrderLine> PosOrderLines => Set<PosOrderLine>();
    public DbSet<PosPayment> PosPayments => Set<PosPayment>();
    public DbSet<PosCashMovement> PosCashMovements => Set<PosCashMovement>();

    // Sales DbSets
    public DbSet<SalesSettings> SalesSettings => Set<SalesSettings>();
    public DbSet<SalesPostingRule> SalesPostingRules => Set<SalesPostingRule>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceLine> SalesInvoiceLines => Set<SalesInvoiceLine>();
    public DbSet<SalesQuote> SalesQuotes => Set<SalesQuote>();
    public DbSet<SalesQuoteLine> SalesQuoteLines => Set<SalesQuoteLine>();
    public DbSet<InstallmentSchedule> InstallmentSchedules => Set<InstallmentSchedule>();
    public DbSet<CustomerLedger> CustomerLedgers => Set<CustomerLedger>();
    public DbSet<ClearingTransaction> ClearingTransactions => Set<ClearingTransaction>();
    public DbSet<TradeInTransaction> TradeInTransactions => Set<TradeInTransaction>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();
    public DbSet<SalesInvoicePayment> SalesInvoicePayments => Set<SalesInvoicePayment>();


    // Procurement DbSets
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<PurchaseRequestLine> PurchaseRequestLines => Set<PurchaseRequestLine>();
    public DbSet<SupplierQuotation> SupplierQuotations => Set<SupplierQuotation>();
    public DbSet<SupplierQuotationLine> SupplierQuotationLines => Set<SupplierQuotationLine>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<SupplierFollowUp> SupplierFollowUps => Set<SupplierFollowUp>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<ReceiptInspection> ReceiptInspections => Set<ReceiptInspection>();
    public DbSet<ReceiptInspectionLine> ReceiptInspectionLines => Set<ReceiptInspectionLine>();
    public DbSet<ProcurementSettings> ProcurementSettings => Set<ProcurementSettings>();

    // Excel Import Audit Log
    public DbSet<ExcelImportLog> ExcelImportLogs => Set<ExcelImportLog>();

    // Identity & System DbSets
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<AppRole> AppRoles => Set<AppRole>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRefreshToken> UserRefreshTokens => Set<UserRefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<Branch> Branches => Set<Branch>();

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (!ChangeTracker.HasChanges())
            return 0;

        bool isInMemory = Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory";
        string cacheKey = isInMemory
            ? string.Empty
            : (Database.GetConnectionString() ?? Database.ProviderName ?? "default");

        // Invalidate cached EnableAuditLog immediately if it is being modified in this save
        bool modifyingAuditSetting = ChangeTracker.Entries<SystemSetting>()
            .Any(e => e.State != EntityState.Unchanged &&
                      string.Equals(e.Entity.Key, "EnableAuditLog", StringComparison.OrdinalIgnoreCase));
        if (modifyingAuditSetting && !string.IsNullOrEmpty(cacheKey))
        {
            _auditSettingCache.TryRemove(cacheKey, out _);
        }

        // Check if audit logging is enabled (with 30s cache for relational DBs)
        bool auditEnabled = false;
        if (!isInMemory &&
            _auditSettingCache.TryGetValue(cacheKey, out var cached) &&
            cached.ExpiresAtUtc > DateTime.UtcNow)
        {
            auditEnabled = cached.Enabled;
        }
        else
        {
            try
            {
                var setting = await SystemSettings
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Key == "EnableAuditLog", cancellationToken);
                auditEnabled = setting?.Value == "true";
                if (!isInMemory && !string.IsNullOrEmpty(cacheKey))
                {
                    _auditSettingCache[cacheKey] = (auditEnabled, DateTime.UtcNow.AddSeconds(30));
                }
            }
            catch
            {
                // Table might not exist yet during initial migration
            }
        }

        if (auditEnabled)
        {
            var auditEntries = AuditableDbContext.GetAuditEntries(ChangeTracker, _currentUserName);
            if (auditEntries.Count == 0)
            {
                return await base.SaveChangesAsync(cancellationToken);
            }

            var useLocalTx = !isInMemory && Database.CurrentTransaction == null;
            await using var tx = useLocalTx ? await Database.BeginTransactionAsync(cancellationToken) : null;

            var result = await base.SaveChangesAsync(cancellationToken);

            // Save audit entries after the main save (so we have generated IDs)
            AuditLogs.AddRange(auditEntries);
            await base.SaveChangesAsync(cancellationToken);

            if (tx != null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            return result;
        }

        return await base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        modelBuilder.Entity<Voucher>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.VoucherNumber).IsUnique();
            entity.Property(e => e.VoucherNumber).HasMaxLength(50).IsRequired();
            entity.Property(e => e.TotalAmount).HasColumnType("decimal(18,4)");
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.Reference).HasMaxLength(200);

            entity.HasOne(e => e.Account)
                  .WithMany()
                  .HasForeignKey(e => e.AccountId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.JournalEntry)
                  .WithMany()
                  .HasForeignKey(e => e.JournalEntryId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.CheckClearingJournalEntry)
                  .WithMany()
                  .HasForeignKey(e => e.CheckClearingJournalEntryId)
                  .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(e => e.Currency)
                  .WithMany()
                  .HasForeignKey(e => e.CurrencyId)
                  .OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(e => e.Reference);
            entity.HasIndex(e => e.VoucherDate);
            entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
        });

        modelBuilder.Entity<JournalEntry>(entity =>
        {
            entity.HasOne(e => e.ReversedFromEntry)
                  .WithMany()
                  .HasForeignKey(e => e.ReversedFromEntryId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<VoucherAllocation>(entity =>
        {
            entity.Property(e => e.AllocatedAmount).HasPrecision(18, 4);
            entity.HasOne(e => e.Voucher)
                  .WithMany(v => v.Allocations)
                  .HasForeignKey(e => e.VoucherId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.SalesInvoice)
                  .WithMany()
                  .HasForeignKey(e => e.SalesInvoiceId)
                  .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.PurchaseInvoice)
                  .WithMany()
                  .HasForeignKey(e => e.PurchaseInvoiceId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<PurchaseInvoice>(entity =>
        {
            entity.HasIndex(e => e.InvoiceNumber).IsUnique();
            entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
            entity.Property(e => e.SubTotal).HasPrecision(18, 4);
            entity.Property(e => e.DiscountAmount).HasPrecision(18, 4);
            entity.Property(e => e.TaxAmount).HasPrecision(18, 4);
            entity.Property(e => e.TotalAmount).HasPrecision(18, 4);
            entity.Property(e => e.PaidAmount).HasPrecision(18, 4);
            entity.Property(e => e.RemainingAmount).HasPrecision(18, 4);
            entity.HasOne(e => e.Vendor).WithMany().HasForeignKey(e => e.VendorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Branch).WithMany().HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Warehouse).WithMany().HasForeignKey(e => e.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.PurchaseOrder).WithMany().HasForeignKey(e => e.PurchaseOrderId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.GoodsReceipt).WithMany().HasForeignKey(e => e.GoodsReceiptId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.CostCenter).WithMany().HasForeignKey(e => e.CostCenterId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.JournalEntry).WithMany().HasForeignKey(e => e.JournalEntryId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.InventoryMovement).WithMany().HasForeignKey(e => e.InventoryMovementId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.OriginalInvoice).WithMany().HasForeignKey(e => e.OriginalInvoiceId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<PurchaseInvoiceLine>(entity =>
        {
            entity.Property(e => e.Quantity).HasPrecision(18, 4);
            entity.Property(e => e.UnitPrice).HasPrecision(18, 4);
            entity.Property(e => e.DiscountAmount).HasPrecision(18, 4);
            entity.Property(e => e.TaxPercentage).HasPrecision(18, 4);
            entity.Property(e => e.TaxAmount).HasPrecision(18, 4);
            entity.Property(e => e.LineTotal).HasPrecision(18, 4);
            entity.HasOne(e => e.PurchaseInvoice).WithMany(i => i.Lines).HasForeignKey(e => e.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Item).WithMany().HasForeignKey(e => e.ItemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BankReconciliation>(entity =>
        {
            entity.Property(e => e.StatementEndingBalance).HasPrecision(18, 4);
            entity.Property(e => e.BookBalance).HasPrecision(18, 4);
            entity.Property(e => e.ClearedBalance).HasPrecision(18, 4);
            entity.Property(e => e.BankChargesAmount).HasPrecision(18, 4);
            entity.Property(e => e.BankInterestAmount).HasPrecision(18, 4);
            entity.HasOne(e => e.Bank).WithMany().HasForeignKey(e => e.BankId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.AdjustmentJournalEntry).WithMany().HasForeignKey(e => e.AdjustmentJournalEntryId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<BankReconciliationLine>(entity =>
        {
            entity.Property(e => e.DebitAmount).HasPrecision(18, 4);
            entity.Property(e => e.CreditAmount).HasPrecision(18, 4);
            entity.HasOne(e => e.BankReconciliation).WithMany(r => r.Lines).HasForeignKey(e => e.BankReconciliationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.JournalEntryLine).WithMany().HasForeignKey(e => e.JournalEntryLineId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FixedAssetCategory>(entity =>
        {
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasOne(e => e.AssetAccount).WithMany().HasForeignKey(e => e.AssetAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.AccumulatedDepreciationAccount).WithMany().HasForeignKey(e => e.AccumulatedDepreciationAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.DepreciationExpenseAccount).WithMany().HasForeignKey(e => e.DepreciationExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FixedAsset>(entity =>
        {
            entity.HasIndex(e => e.AssetCode).IsUnique();
            entity.Property(e => e.PurchaseCost).HasPrecision(18, 4);
            entity.Property(e => e.SalvageValue).HasPrecision(18, 4);
            entity.Property(e => e.AccumulatedDepreciation).HasPrecision(18, 4);
            entity.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CostCenter).WithMany().HasForeignKey(e => e.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AssetDepreciationEntry>(entity =>
        {
            entity.Property(e => e.Amount).HasPrecision(18, 4);
            entity.HasOne(e => e.FixedAsset).WithMany(a => a.DepreciationEntries).HasForeignKey(e => e.FixedAssetId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.JournalEntry).WithMany().HasForeignKey(e => e.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Budget>(entity =>
        {
            entity.HasOne(e => e.FiscalYear).WithMany().HasForeignKey(e => e.FiscalYearId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CostCenter).WithMany().HasForeignKey(e => e.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BudgetLine>(entity =>
        {
            entity.Property(e => e.AllocatedAmount).HasPrecision(18, 4);
            entity.HasOne(e => e.Budget).WithMany(b => b.Lines).HasForeignKey(e => e.BudgetId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Account).WithMany().HasForeignKey(e => e.AccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CostCenter).WithMany().HasForeignKey(e => e.CostCenterId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<RecurringJournalTemplate>(entity =>
        {
            entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
            entity.HasOne(e => e.Currency).WithMany().HasForeignKey(e => e.CurrencyId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<RecurringJournalTemplateLine>(entity =>
        {
            entity.Property(e => e.DebitAmount).HasPrecision(18, 4);
            entity.Property(e => e.CreditAmount).HasPrecision(18, 4);
            entity.HasOne(e => e.RecurringJournalTemplate).WithMany(t => t.Lines).HasForeignKey(e => e.RecurringJournalTemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Account).WithMany().HasForeignKey(e => e.AccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CostCenter).WithMany().HasForeignKey(e => e.CostCenterId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.Vendor).WithMany().HasForeignKey(e => e.VendorId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<AccountingAttachment>(entity =>
        {
            entity.HasOne(e => e.JournalEntry).WithMany().HasForeignKey(e => e.JournalEntryId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.Voucher).WithMany().HasForeignKey(e => e.VoucherId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<VendorLedger>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Debit).HasPrecision(18, 4);
            entity.Property(e => e.Credit).HasPrecision(18, 4);
            entity.Property(e => e.RunningBalance).HasPrecision(18, 4);
            entity.HasOne(e => e.Vendor)
                  .WithMany()
                  .HasForeignKey(e => e.VendorId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FiscalYearOpeningBalance>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DebitBalance).HasPrecision(18, 4);
            entity.Property(e => e.CreditBalance).HasPrecision(18, 4);
            entity.HasOne(e => e.FiscalYear)
                  .WithMany(y => y.OpeningBalances)
                  .HasForeignKey(e => e.FiscalYearId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Account)
                  .WithMany()
                  .HasForeignKey(e => e.AccountId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CostCenter)
                  .WithMany()
                  .HasForeignKey(e => e.CostCenterId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Customer)
                  .WithMany()
                  .HasForeignKey(e => e.CustomerId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Vendor)
                  .WithMany()
                  .HasForeignKey(e => e.VendorId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FiscalYear>(entity =>
        {
            entity.HasOne(e => e.ClosingJournalEntry)
                  .WithMany()
                  .HasForeignKey(e => e.ClosingJournalEntryId)
                  .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(e => e.OpeningJournalEntry)
                  .WithMany()
                  .HasForeignKey(e => e.OpeningJournalEntryId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<UserBank>().HasKey(x => new { x.UserId, x.BankId });
        modelBuilder.Entity<UserSafe>().HasKey(x => new { x.UserId, x.SafeId });
        // Force rebuild infrastructure to reset Smart App Control cache
        modelBuilder.Entity<UserAccount>().HasKey(x => new { x.UserId, x.AccountId });
        modelBuilder.Entity<UserCustomer>().HasKey(x => new { x.UserId, x.CustomerId });
        modelBuilder.Entity<UserVendor>().HasKey(x => new { x.UserId, x.VendorId });
        modelBuilder.Entity<UserWarehouse>().HasKey(x => new { x.UserId, x.WarehouseId });
        modelBuilder.Entity<UserBranch>(entity =>
        {
            entity.HasKey(ub => new { ub.UserId, ub.BranchId });
            
            entity.HasOne(ub => ub.User)
                  .WithMany()
                  .HasForeignKey(ub => ub.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
                  
            entity.HasOne(ub => ub.Branch)
                  .WithMany()
                  .HasForeignKey(ub => ub.BranchId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Customer>()
            .HasOne(c => c.LinkedVendor)
            .WithOne(v => v.LinkedCustomer)
            .HasForeignKey<Customer>(c => c.LinkedVendorId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<SalesPostingRule>(entity =>
        {
            entity.HasOne(e => e.RevenueAccount).WithMany().HasForeignKey(e => e.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CostOfGoodsAccount).WithMany().HasForeignKey(e => e.CostOfGoodsAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.InventoryAccount).WithMany().HasForeignKey(e => e.InventoryAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.DiscountAccount).WithMany().HasForeignKey(e => e.DiscountAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.TaxAccount).WithMany().HasForeignKey(e => e.TaxAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Branch).WithMany().HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.ItemCategory).WithMany().HasForeignKey(e => e.ItemCategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Item).WithMany().HasForeignKey(e => e.ItemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesInvoice>(entity =>
        {
            entity.Property(e => e.InvoiceNumber).HasMaxLength(50);
            entity.HasIndex(e => e.InvoiceNumber);
            entity.HasIndex(e => new { e.Status, e.InvoiceDate });
            entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Branch).WithMany().HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Warehouse).WithMany().HasForeignKey(e => e.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.PriceList).WithMany().HasForeignKey(e => e.PriceListId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.GuarantorEmployee).WithMany().HasForeignKey(e => e.GuarantorEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.SourceQuote).WithMany().HasForeignKey(e => e.SourceQuoteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.JournalEntry).WithMany().HasForeignKey(e => e.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.ModifiedFromInvoice).WithMany().HasForeignKey(e => e.ModifiedFromInvoiceId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesInvoiceLine>(entity =>
        {
            entity.HasOne(e => e.SalesInvoice).WithMany(i => i.Lines).HasForeignKey(e => e.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Item).WithMany().HasForeignKey(e => e.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.ItemSerial).WithMany().HasForeignKey(e => e.ItemSerialId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesInvoicePayment>(entity =>
        {
            entity.HasOne(e => e.SalesInvoice).WithMany(i => i.Payments).HasForeignKey(e => e.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.PaymentMethod).WithMany().HasForeignKey(e => e.PaymentMethodId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesQuote>(entity =>
        {
            entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Branch).WithMany().HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesQuoteLine>(entity =>
        {
            entity.HasOne(e => e.SalesQuote).WithMany(q => q.Lines).HasForeignKey(e => e.SalesQuoteId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Item).WithMany().HasForeignKey(e => e.ItemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InstallmentSchedule>(entity =>
        {
            entity.HasOne(e => e.SalesInvoice).WithMany(i => i.Installments).HasForeignKey(e => e.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.PosPayment).WithMany().HasForeignKey(e => e.PosPaymentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CustomerLedger>(entity =>
        {
            entity.HasIndex(e => e.TransactionDate);
            entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<VendorLedger>(entity =>
        {
            entity.HasIndex(e => e.TransactionDate);
        });

        modelBuilder.Entity<SystemSetting>(entity =>
        {
            entity.Property(e => e.Key).HasMaxLength(200);
            entity.Property(e => e.Group).HasMaxLength(100);
            entity.HasIndex(e => e.Key);
            entity.HasIndex(e => e.Group);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.Property(e => e.UserName).HasMaxLength(200);
            entity.Property(e => e.EntityType).HasMaxLength(150);
            entity.Property(e => e.Action).HasMaxLength(50);
            entity.HasIndex(e => e.Timestamp);
            entity.HasIndex(e => e.UserName);
            entity.HasIndex(e => e.EntityType);
        });

        modelBuilder.Entity<ClearingTransaction>(entity =>
        {
            entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Vendor).WithMany().HasForeignKey(e => e.VendorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.JournalEntry).WithMany().HasForeignKey(e => e.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TradeInTransaction>(entity =>
        {
            entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Item).WithMany().HasForeignKey(e => e.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.DestinationWarehouse).WithMany().HasForeignKey(e => e.DestinationWarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Branch).WithMany().HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.SalesInvoice).WithMany().HasForeignKey(e => e.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.JournalEntry).WithMany().HasForeignKey(e => e.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserRefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Token).HasMaxLength(250).IsRequired();
            entity.HasOne(e => e.AppUser)
                  .WithMany()
                  .HasForeignKey(e => e.AppUserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Optimistic Concurrency (RowVersion) & Accounting Performance Indexes
        modelBuilder.Entity<Account>(entity =>
        {
            entity.Property(e => e.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.Property(e => e.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<Vendor>(entity =>
        {
            entity.Property(e => e.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<Voucher>(entity =>
        {
            entity.Property(e => e.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<JournalEntry>(entity =>
        {
            entity.Property(e => e.RowVersion).IsRowVersion();
            entity.HasIndex(e => new { e.Status, e.EntryDate });
            entity.HasIndex(e => e.FiscalPeriodId);
        });
        modelBuilder.Entity<JournalEntryLine>(entity =>
        {
            entity.HasIndex(e => new { e.AccountId, e.JournalEntryId });
            entity.HasIndex(e => e.CostCenterId);
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.VendorId);
        });

        // Apply all configurations from this assembly
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}

