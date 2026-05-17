using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Infrastructure.Data;

public static class DbInitializer
{
    public static void Initialize(ERPDbContext context)
    {
        // Seed accounts if none exist
        if (!context.Accounts.Any())
        {
            var accounts = new Account[]
            {
                new Account { AccountCode = "1", AccountNameAr = "الأصول", AccountNameEn = "Assets", AccountType = AccountType.Asset, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "2", AccountNameAr = "الخصوم", AccountNameEn = "Liabilities", AccountType = AccountType.Liability, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "3", AccountNameAr = "حقوق الملكية", AccountNameEn = "Equity", AccountType = AccountType.Equity, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "4", AccountNameAr = "الإيرادات", AccountNameEn = "Revenues", AccountType = AccountType.Revenue, AccountNature = AccountNature.Credit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow },
                new Account { AccountCode = "5", AccountNameAr = "المصروفات", AccountNameEn = "Expenses", AccountType = AccountType.Expense, AccountNature = AccountNature.Debit, Level = 1, IsSummary = true, CreatedAt = DateTime.UtcNow }
            };
            context.Accounts.AddRange(accounts);
            context.SaveChanges();
        }

        // Seed currencies if none exist
        if (!context.Currencies.Any())
        {
            var currencies = new Currency[]
            {
                new Currency { Code = "SAR", NameAr = "ريال سعودي", NameEn = "Saudi Riyal", ExchangeRate = 1m, IsBaseCurrency = true, CreatedAt = DateTime.UtcNow },
                new Currency { Code = "USD", NameAr = "دولار أمريكي", NameEn = "US Dollar", ExchangeRate = 3.75m, IsBaseCurrency = false, CreatedAt = DateTime.UtcNow }
            };
            context.Currencies.AddRange(currencies);
            context.SaveChanges();
        }

        // Seed fiscal year if none exist
        if (!context.FiscalYears.Any())
        {
            var fiscalYear = new FiscalYear
            {
                YearName = "2026",
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                IsClosed = false,
                CreatedAt = DateTime.UtcNow
            };
            context.FiscalYears.Add(fiscalYear);
            context.SaveChanges();

            var monthNames = new[] { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
            for (int m = 1; m <= 12; m++)
            {
                context.FiscalPeriods.Add(new FiscalPeriod
                {
                    FiscalYearId = fiscalYear.Id,
                    PeriodName = monthNames[m - 1] + " 2026",
                    PeriodNumber = m,
                    StartDate = new DateTime(2026, m, 1),
                    EndDate = new DateTime(2026, m, DateTime.DaysInMonth(2026, m)),
                    IsClosed = false,
                    CreatedAt = DateTime.UtcNow
                });
            }
            context.SaveChanges();
        }
    }
}
