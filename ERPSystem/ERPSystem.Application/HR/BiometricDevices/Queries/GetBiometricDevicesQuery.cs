using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.BiometricDevices.Queries;

public class GetBiometricDevicesQuery : IRequest<List<BiometricDevice>>
{
}

public class GetBiometricDevicesQueryHandler : IRequestHandler<GetBiometricDevicesQuery, List<BiometricDevice>>
{
    private readonly IERPDbContext _context;

    public GetBiometricDevicesQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<BiometricDevice>> Handle(GetBiometricDevicesQuery request, CancellationToken cancellationToken)
    {
        return await _context.BiometricDevices
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }
}
