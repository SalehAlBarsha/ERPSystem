using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Infrastructure.Data;

public static class DbInitializer
{
    public static void Initialize(ERPDbContext context)
    {
        // Check if database has any accounts
        if (context.Accounts.Any())
        {
            return; // DB has been seeded
        }

        var accounts = new Account[]
        {
            new Account { AccountCode = "1", AccountNameAr = "الأصول", AccountNameEn = "Assets", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "2", AccountNameAr = "الخصوم", AccountNameEn = "Liabilities", AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "3", AccountNameAr = "حقوق الملكية", AccountNameEn = "Equity", AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "4", AccountNameAr = "الإيرادات", AccountNameEn = "Revenues", AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
            new Account { AccountCode = "5", AccountNameAr = "المصروفات", AccountNameEn = "Expenses", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow }
        };

        context.Accounts.AddRange(accounts);
        
        var currencies = new Currency[]
        {
            new Currency { Code = "SAR", NameAr = "ريال سعودي", NameEn = "Saudi Riyal", ExchangeRate = 1m, IsBaseCurrency = true, CreatedAt = DateTime.UtcNow },
            new Currency { Code = "USD", NameAr = "دولار أمريكي", NameEn = "US Dollar", ExchangeRate = 3.75m, IsBaseCurrency = false, CreatedAt = DateTime.UtcNow }
        };
        
        context.Currencies.AddRange(currencies);
        
        context.SaveChanges();
    }
}
