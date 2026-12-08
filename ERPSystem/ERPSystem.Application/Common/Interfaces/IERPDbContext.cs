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

using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ERPSystem.Application.Common.Interfaces;

public interface IERPDbContext
{
    DbSet<Account> Accounts { get; }
    DbSet<Currency> Currencies { get; }
    DbSet<JournalEntry> JournalEntries { get; }
    DbSet<AccountingSettings> AccountingSettings { get; }
    DbSet<JournalEntryLine> JournalEntryLines { get; }
    DbSet<FiscalYear> FiscalYears { get; }
    DbSet<FiscalPeriod> FiscalPeriods { get; }
    DbSet<Voucher> Vouchers { get; }
    DbSet<VoucherLine> VoucherLines { get; }
    DbSet<CostCenter> CostCenters { get; }
    DbSet<Safe> Safes { get; }
    DbSet<Bank> Banks { get; }
    DbSet<Customer> Customers { get; }
    DbSet<Vendor> Vendors { get; }
    DbSet<VendorLedger> VendorLedgers { get; }
    DbSet<FiscalYearOpeningBalance> FiscalYearOpeningBalances { get; }
    DbSet<VoucherAllocation> VoucherAllocations { get; }
    DbSet<BankReconciliation> BankReconciliations { get; }
    DbSet<BankReconciliationLine> BankReconciliationLines { get; }
    DbSet<FixedAssetCategory> FixedAssetCategories { get; }
    DbSet<FixedAsset> FixedAssets { get; }
    DbSet<AssetDepreciationEntry> AssetDepreciationEntries { get; }
    DbSet<Budget> Budgets { get; }
    DbSet<BudgetLine> BudgetLines { get; }
    DbSet<RecurringJournalTemplate> RecurringJournalTemplates { get; }
    DbSet<RecurringJournalTemplateLine> RecurringJournalTemplateLines { get; }
    DbSet<AccountingAttachment> AccountingAttachments { get; }
    DbSet<Employee> Employees { get; }
    DbSet<Department> Departments { get; }
    DbSet<Position> Positions { get; }

    // RLS DbSets
    DbSet<UserBank> UserBanks { get; }
    DbSet<UserSafe> UserSafes { get; }
    DbSet<UserAccount> UserAccounts { get; }
    DbSet<UserCustomer> UserCustomers { get; }
    DbSet<UserVendor> UserVendors { get; }
    DbSet<CustomerCategory> CustomerCategories { get; }
    DbSet<VendorCategory> VendorCategories { get; }
    DbSet<UserCustomerCategory> UserCustomerCategories { get; }
    DbSet<UserVendorCategory> UserVendorCategories { get; }
    
    DbSet<AppUser> AppUsers { get; }
    DbSet<AppRole> AppRoles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserRefreshToken> UserRefreshTokens { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SystemSetting> SystemSettings { get; }
    DbSet<Branch> Branches { get; }
    
    // HR Phase 2 DbSets
    DbSet<LeaveRequest> LeaveRequests { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<AttendancePolicy> AttendancePolicies { get; }
    DbSet<Payroll> Payrolls { get; }
    DbSet<PayrollLine> PayrollLines { get; }
    
    // HR Advanced Development DbSets
    DbSet<EmployeeDocument> EmployeeDocuments { get; }
    DbSet<EmployeeAsset> EmployeeAssets { get; }
    DbSet<LeaveAllocation> LeaveAllocations { get; }
    DbSet<AttendanceCorrection> AttendanceCorrections { get; }
    DbSet<BiometricDevice> BiometricDevices { get; }
    DbSet<EmployeePositionHistory> EmployeePositionHistories { get; }
    
    // Inventory DbSets
    DbSet<ItemCategory> ItemCategories { get; }
    DbSet<UnitOfMeasure> UnitsOfMeasure { get; }
    DbSet<Warehouse> Warehouses { get; }
    DbSet<Item> Items { get; }
    DbSet<InventoryMovement> InventoryMovements { get; }
    DbSet<InventoryMovementLine> InventoryMovementLines { get; }
    DbSet<ItemWarehouseBalance> ItemWarehouseBalances { get; }
    DbSet<UserWarehouse> UserWarehouses { get; }
    DbSet<ItemBarcode> ItemBarcodes { get; }
    DbSet<ItemBatch> ItemBatches { get; }
    DbSet<ItemBatchBalance> ItemBatchBalances { get; }
    DbSet<ItemSerial> ItemSerials { get; }
    DbSet<InventoryMovementLineSerial> InventoryMovementLineSerials { get; }
    DbSet<PhysicalCount> PhysicalCounts { get; }
    DbSet<PhysicalCountLine> PhysicalCountLines { get; }
    
    // PriceList DbSets
    DbSet<PriceList> PriceLists { get; }
    DbSet<PriceListItem> PriceListItems { get; }
    DbSet<ItemComponent> ItemComponents { get; }
    DbSet<PriceListItemComponent> PriceListItemComponents { get; }
    
    // PaymentMethod DbSets
    DbSet<PaymentMethod> PaymentMethods { get; }

    // POS DbSets
    DbSet<PosConfig> PosConfigs { get; }
    DbSet<PosConfigWarehouse> PosConfigWarehouses { get; }
    DbSet<PosConfigPaymentMethod> PosConfigPaymentMethods { get; }
    DbSet<PosSession> PosSessions { get; }
    DbSet<PosOrder> PosOrders { get; }
    DbSet<PosOrderLine> PosOrderLines { get; }
    DbSet<PosPayment> PosPayments { get; }
    DbSet<PosCashMovement> PosCashMovements { get; }

    // Sales DbSets
    DbSet<SalesSettings> SalesSettings { get; }
    DbSet<SalesPostingRule> SalesPostingRules { get; }
    DbSet<SalesInvoice> SalesInvoices { get; }
    DbSet<SalesInvoiceLine> SalesInvoiceLines { get; }
    DbSet<SalesQuote> SalesQuotes { get; }
    DbSet<SalesQuoteLine> SalesQuoteLines { get; }
    DbSet<InstallmentSchedule> InstallmentSchedules { get; }
    DbSet<CustomerLedger> CustomerLedgers { get; }
    DbSet<ClearingTransaction> ClearingTransactions { get; }
    DbSet<TradeInTransaction> TradeInTransactions { get; }
    DbSet<UserBranch> UserBranches { get; }
    DbSet<SalesInvoicePayment> SalesInvoicePayments { get; }

    
    // Procurement DbSets
    DbSet<PurchaseRequest> PurchaseRequests { get; }
    DbSet<PurchaseRequestLine> PurchaseRequestLines { get; }
    DbSet<SupplierQuotation> SupplierQuotations { get; }
    DbSet<SupplierQuotationLine> SupplierQuotationLines { get; }
    DbSet<PurchaseOrder> PurchaseOrders { get; }
    DbSet<PurchaseOrderLine> PurchaseOrderLines { get; }
    DbSet<SupplierFollowUp> SupplierFollowUps { get; }
    DbSet<GoodsReceipt> GoodsReceipts { get; }
    DbSet<GoodsReceiptLine> GoodsReceiptLines { get; }
    DbSet<ReceiptInspection> ReceiptInspections { get; }
    DbSet<ReceiptInspectionLine> ReceiptInspectionLines { get; }
    DbSet<ProcurementSettings> ProcurementSettings { get; }
    DbSet<PurchaseInvoice> PurchaseInvoices { get; }
    DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines { get; }
    
    // Excel Import Audit Log
    DbSet<ExcelImportLog> ExcelImportLogs { get; }
    
    // Required for ExcelImportServiceBase (Transaction + ChangeTracker)
    DatabaseFacade Database { get; }
    ChangeTracker ChangeTracker { get; }
    
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
