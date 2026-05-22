using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeDocuments.Commands;

public class DeleteEmployeeDocumentCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteEmployeeDocumentCommandHandler : IRequestHandler<DeleteEmployeeDocumentCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteEmployeeDocumentCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteEmployeeDocumentCommand request, CancellationToken cancellationToken)
    {
        var doc = await _context.EmployeeDocuments
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (doc == null) return false;

        _context.EmployeeDocuments.Remove(doc);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
