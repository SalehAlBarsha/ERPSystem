using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.Settings.Commands;

public class UpdateAccountingSettingsCommand : IRequest<bool>
{
    public string IncomeStatementRevenueAccounts { get; set; } = string.Empty;
    public string IncomeStatementCOGSAccounts { get; set; } = string.Empty;
    public string IncomeStatementAdminExpensesAccounts { get; set; } = string.Empty;
    public string IncomeStatementSellingExpensesAccounts { get; set; } = string.Empty;
    public string IncomeStatementOtherRevenuesAccounts { get; set; } = string.Empty;
    public string IncomeStatementOtherExpensesAccounts { get; set; } = string.Empty;

    public string RevenueExpenseRevenueAccounts { get; set; } = string.Empty;
    public string RevenueExpenseExpenseAccounts { get; set; } = string.Empty;
    public bool AllowEditPostedEntries { get; set; }
}

public class UpdateAccountingSettingsCommandHandler : IRequestHandler<UpdateAccountingSettingsCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateAccountingSettingsCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateAccountingSettingsCommand request, CancellationToken cancellationToken)
    {
        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings == null)
        {
            settings = new Domain.Accounting.Entities.AccountingSettings();
            _context.AccountingSettings.Add(settings);
        }

        settings.IncomeStatementRevenueAccounts = request.IncomeStatementRevenueAccounts;
        settings.IncomeStatementCOGSAccounts = request.IncomeStatementCOGSAccounts;
        settings.IncomeStatementAdminExpensesAccounts = request.IncomeStatementAdminExpensesAccounts;
        settings.IncomeStatementSellingExpensesAccounts = request.IncomeStatementSellingExpensesAccounts;
        settings.IncomeStatementOtherRevenuesAccounts = request.IncomeStatementOtherRevenuesAccounts;
        settings.IncomeStatementOtherExpensesAccounts = request.IncomeStatementOtherExpensesAccounts;
        settings.RevenueExpenseRevenueAccounts = request.RevenueExpenseRevenueAccounts;
        settings.RevenueExpenseExpenseAccounts = request.RevenueExpenseExpenseAccounts;
        settings.AllowEditPostedEntries = request.AllowEditPostedEntries;
        settings.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
