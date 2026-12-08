using ERPSystem.Application.Accounting.Settings.DTOs;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.Settings.Queries;

public class GetAccountingSettingsQuery : IRequest<AccountingSettingsDto> { }

public class GetAccountingSettingsQueryHandler : IRequestHandler<GetAccountingSettingsQuery, AccountingSettingsDto>
{
    private readonly IERPDbContext _context;

    public GetAccountingSettingsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<AccountingSettingsDto> Handle(GetAccountingSettingsQuery request, CancellationToken cancellationToken)
    {
        var settings = await _context.AccountingSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken) ?? new AccountingSettings();

        return new AccountingSettingsDto
        {
            Id = settings.Id,
            IncomeStatementRevenueAccounts = settings.IncomeStatementRevenueAccounts,
            IncomeStatementCOGSAccounts = settings.IncomeStatementCOGSAccounts,
            IncomeStatementAdminExpensesAccounts = settings.IncomeStatementAdminExpensesAccounts,
            IncomeStatementSellingExpensesAccounts = settings.IncomeStatementSellingExpensesAccounts,
            IncomeStatementOtherRevenuesAccounts = settings.IncomeStatementOtherRevenuesAccounts,
            IncomeStatementOtherExpensesAccounts = settings.IncomeStatementOtherExpensesAccounts,
            RevenueExpenseRevenueAccounts = settings.RevenueExpenseRevenueAccounts,
            RevenueExpenseExpenseAccounts = settings.RevenueExpenseExpenseAccounts,
            AllowEditPostedEntries = settings.AllowEditPostedEntries,
            RetainedEarningsAccountId = settings.RetainedEarningsAccountId,
            UseCheckLifecycle = settings.UseCheckLifecycle,
            ChecksUnderCollectionAccountId = settings.ChecksUnderCollectionAccountId,
            NotesPayableAccountId = settings.NotesPayableAccountId,
            FxGainAccountId = settings.FxGainAccountId,
            FxLossAccountId = settings.FxLossAccountId,
            OpeningBalanceMode = settings.OpeningBalanceMode,
            PartyBalanceSource = settings.PartyBalanceSource
        };
    }
}
