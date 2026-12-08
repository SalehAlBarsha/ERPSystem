using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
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

    public int? RetainedEarningsAccountId { get; set; }
    public bool UseCheckLifecycle { get; set; } = true;
    public int? ChecksUnderCollectionAccountId { get; set; }
    public int? NotesPayableAccountId { get; set; }
    public int? FxGainAccountId { get; set; }
    public int? FxLossAccountId { get; set; }
    public OpeningBalanceMode OpeningBalanceMode { get; set; } = OpeningBalanceMode.AccountField;
    public PartyBalanceSource PartyBalanceSource { get; set; } = PartyBalanceSource.StoredLedger;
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
        if (!Enum.IsDefined(typeof(OpeningBalanceMode), request.OpeningBalanceMode))
            throw new Exception("وضع الأرصدة الافتتاحية غير صالح.");
        if (!Enum.IsDefined(typeof(PartyBalanceSource), request.PartyBalanceSource))
            throw new Exception("مصدر أرصدة العملاء والموردين غير صالح.");

        var checkAccountIds = new List<int>();
        if (request.RetainedEarningsAccountId.HasValue) checkAccountIds.Add(request.RetainedEarningsAccountId.Value);
        if (request.ChecksUnderCollectionAccountId.HasValue) checkAccountIds.Add(request.ChecksUnderCollectionAccountId.Value);
        if (request.NotesPayableAccountId.HasValue) checkAccountIds.Add(request.NotesPayableAccountId.Value);
        if (request.FxGainAccountId.HasValue) checkAccountIds.Add(request.FxGainAccountId.Value);
        if (request.FxLossAccountId.HasValue) checkAccountIds.Add(request.FxLossAccountId.Value);

        if (checkAccountIds.Any())
        {
            var accounts = await _context.Accounts
                .AsNoTracking()
                .Where(a => checkAccountIds.Contains(a.Id))
                .ToListAsync(cancellationToken);

            foreach (var accId in checkAccountIds.Distinct())
            {
                var acc = accounts.FirstOrDefault(a => a.Id == accId);
                if (acc == null) throw new Exception($"الحساب المحدد (ID: {accId}) غير موجود.");
                if (acc.IsSummary || !acc.IsActive) throw new Exception($"الحساب '{acc.AccountNameAr}' يجب أن يكون نشطاً وغير تجميعي.");
            }
        }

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
        settings.RetainedEarningsAccountId = request.RetainedEarningsAccountId;
        settings.UseCheckLifecycle = request.UseCheckLifecycle;
        settings.ChecksUnderCollectionAccountId = request.ChecksUnderCollectionAccountId;
        settings.NotesPayableAccountId = request.NotesPayableAccountId;
        settings.FxGainAccountId = request.FxGainAccountId;
        settings.FxLossAccountId = request.FxLossAccountId;
        settings.OpeningBalanceMode = request.OpeningBalanceMode;
        settings.PartyBalanceSource = request.PartyBalanceSource;
        settings.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
