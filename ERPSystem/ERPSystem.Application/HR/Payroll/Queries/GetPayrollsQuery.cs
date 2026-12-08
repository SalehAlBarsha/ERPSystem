using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Payroll.Queries;

public class GetPayrollsQuery : IRequest<List<Domain.HR.Entities.Payroll>>
{
}

public class GetPayrollsQueryHandler : IRequestHandler<GetPayrollsQuery, List<Domain.HR.Entities.Payroll>>
{
    private readonly IERPDbContext _context;

    public GetPayrollsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<Domain.HR.Entities.Payroll>> Handle(GetPayrollsQuery request, CancellationToken cancellationToken)
    {
        return await _context.Payrolls
            .AsNoTracking()
            .Include(p => p.FiscalPeriod)
            .Include(p => p.JournalEntry)
            .Include(p => p.Lines)
                .ThenInclude(l => l.Employee)
                    .ThenInclude(e => e.CostCenter)
            .ToListAsync(cancellationToken);
    }
}
