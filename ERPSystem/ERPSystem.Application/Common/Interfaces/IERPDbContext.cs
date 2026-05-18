using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Common.Interfaces;

public interface IERPDbContext
{
    DbSet<Account> Accounts { get; }
    DbSet<Currency> Currencies { get; }
    DbSet<JournalEntry> JournalEntries { get; }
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
    
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
