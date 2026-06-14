using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Sales.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Queries;

public class GetInstallmentsQuery : IRequest<List<InstallmentScheduleDto>>
{
    public int? CustomerId { get; set; }
    public int? SalesInvoiceId { get; set; }
    public string? Status { get; set; }
}

public class GetInstallmentsQueryHandler : IRequestHandler<GetInstallmentsQuery, List<InstallmentScheduleDto>>
{
    private readonly IERPDbContext _context;
    public GetInstallmentsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<InstallmentScheduleDto>> Handle(GetInstallmentsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.InstallmentSchedules
            .Include(ins => ins.SalesInvoice)
            .AsQueryable();

        if (request.CustomerId.HasValue)
        {
            query = query.Where(ins => ins.SalesInvoice.CustomerId == request.CustomerId.Value);
        }

        if (request.SalesInvoiceId.HasValue)
        {
            query = query.Where(ins => ins.SalesInvoiceId == request.SalesInvoiceId.Value);
        }

        if (!string.IsNullOrEmpty(request.Status) && Enum.TryParse<Domain.Sales.Enums.InstallmentStatus>(request.Status, out var statusEnum))
        {
            query = query.Where(ins => ins.Status == statusEnum);
        }

        return await query
            .OrderBy(ins => ins.DueDate)
            .Select(ins => new InstallmentScheduleDto
            {
                Id = ins.Id,
                SalesInvoiceId = ins.SalesInvoiceId,
                SalesInvoiceNumber = ins.SalesInvoice.InvoiceNumber,
                InstallmentNumber = ins.InstallmentNumber,
                DueDate = ins.DueDate,
                Amount = ins.Amount,
                PaidAmount = ins.PaidAmount,
                RemainingAmount = ins.RemainingAmount,
                Status = ins.Status,
                PaidDate = ins.PaidDate,
                PosPaymentId = ins.PosPaymentId,
                Notes = ins.Notes
            })
            .ToListAsync(cancellationToken);
    }
}
