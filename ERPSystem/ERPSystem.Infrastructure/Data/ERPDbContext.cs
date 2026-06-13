using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Common.Entities;
using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Infrastructure.Data;

public class ERPDbContext : DbContext, IERPDbContext
{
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
    public DbSet<JournalEntryLine> JournalEntryLines => Set<JournalEntryLine>();
    public DbSet<FiscalYear> FiscalYears => Set<FiscalYear>();
    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<VoucherLine> VoucherLines => Set<VoucherLine>();
    public DbSet<CostCenter> CostCenters => Set<CostCenter>();
    public DbSet<Safe> Safes => Set<Safe>();
    public DbSet<Bank> Banks => Set<Bank>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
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
        // Check if audit logging is enabled
        bool auditEnabled = false;
        try
        {
            var setting = await SystemSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == "EnableAuditLog", cancellationToken);
            auditEnabled = setting?.Value == "true";
        }
        catch
        {
            // Table might not exist yet during initial migration
        }

        if (auditEnabled)
        {
            var auditEntries = AuditableDbContext.GetAuditEntries(ChangeTracker, _currentUserName);
            var result = await base.SaveChangesAsync(cancellationToken);

            // Save audit entries after the main save (so we have generated IDs)
            if (auditEntries.Count > 0)
            {
                AuditLogs.AddRange(auditEntries);
                await base.SaveChangesAsync(cancellationToken);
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
        });

        modelBuilder.Entity<UserBank>().HasKey(x => new { x.UserId, x.BankId });
        modelBuilder.Entity<UserSafe>().HasKey(x => new { x.UserId, x.SafeId });
        modelBuilder.Entity<UserAccount>().HasKey(x => new { x.UserId, x.AccountId });
        modelBuilder.Entity<UserCustomer>().HasKey(x => new { x.UserId, x.CustomerId });
        modelBuilder.Entity<UserVendor>().HasKey(x => new { x.UserId, x.VendorId });
        modelBuilder.Entity<UserWarehouse>().HasKey(x => new { x.UserId, x.WarehouseId });

        modelBuilder.Entity<UserRefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Token).HasMaxLength(250).IsRequired();
            entity.HasOne(e => e.AppUser)
                  .WithMany()
                  .HasForeignKey(e => e.AppUserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Apply all configurations from this assembly
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}

