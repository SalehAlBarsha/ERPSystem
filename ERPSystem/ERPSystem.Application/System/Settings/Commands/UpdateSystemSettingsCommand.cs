using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.System.Settings.Commands;

public class UpdateSystemSettingsCommand : IRequest<bool>
{
    public Dictionary<string, string> Settings { get; set; } = new();
}

public class UpdateSystemSettingsCommandHandler : IRequestHandler<UpdateSystemSettingsCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateSystemSettingsCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateSystemSettingsCommand request, CancellationToken cancellationToken)
    {
        var keys = request.Settings.Keys.ToList();
        var existingSettings = await _context.SystemSettings
            .Where(s => keys.Contains(s.Key))
            .ToListAsync(cancellationToken);

        var existingKeys = existingSettings.Select(s => s.Key).ToHashSet();

        foreach (var setting in existingSettings)
        {
            if (request.Settings.TryGetValue(setting.Key, out var newValue))
            {
                setting.Value = newValue;
            }
        }

        foreach (var key in keys)
        {
            if (!existingKeys.Contains(key))
            {
                var val = request.Settings[key];
                var group = "General";
                if (key == "DefaultCustomerAccountId" || key == "DefaultVendorAccountId")
                {
                    group = "Accounting";
                }
                else if (key == "POSRevenueAccountId" || key == "POSTaxAccountId" || key == "CashDifferenceAccountId" || key == "PettyCashAccountId" || key == "MainSafeAccountId" || key == "BankFeesAccountId")
                {
                    group = "POS";
                }
                else if (key.StartsWith("Inventory") || key.EndsWith("AccountId") || key == "COGSAccountId")
                {
                    group = "Inventory";
                }
                else if (key.StartsWith("HR") || key.StartsWith("Payroll"))
                {
                    group = "HR";
                }
                
                _context.SystemSettings.Add(new SystemSetting
                {
                    Key = key,
                    Value = val ?? string.Empty,
                    Group = group
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
