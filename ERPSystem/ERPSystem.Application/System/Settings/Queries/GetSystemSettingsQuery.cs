using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ERPSystem.Domain.System.Entities;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.System.Settings.Queries;

public class GetSystemSettingsQuery : IRequest<List<SystemSetting>>
{
    public string? Group { get; set; }
}

public class GetSystemSettingsQueryHandler : IRequestHandler<GetSystemSettingsQuery, List<SystemSetting>>
{
    private readonly IERPDbContext _context;

    public GetSystemSettingsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<SystemSetting>> Handle(GetSystemSettingsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.SystemSettings.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(request.Group))
        {
            query = query.Where(s => s.Group == request.Group);
        }
        else
        {
            query = query.Where(s => s.Group != "UserPreference");
        }

        return await query.ToListAsync(cancellationToken);
    }
}
