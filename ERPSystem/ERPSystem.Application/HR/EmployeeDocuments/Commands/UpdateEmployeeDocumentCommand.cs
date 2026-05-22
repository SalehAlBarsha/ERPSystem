using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeDocuments.Commands;

public class UpdateEmployeeDocumentCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public string? IssuingAuthority { get; set; }
    public string? AttachmentPath { get; set; }
}

public class UpdateEmployeeDocumentCommandHandler : IRequestHandler<UpdateEmployeeDocumentCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateEmployeeDocumentCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateEmployeeDocumentCommand request, CancellationToken cancellationToken)
    {
        var doc = await _context.EmployeeDocuments
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (doc == null) return false;

        doc.DocumentType = request.DocumentType;
        doc.DocumentNumber = request.DocumentNumber;
        doc.IssueDate = request.IssueDate.Date;
        doc.ExpiryDate = request.ExpiryDate.Date;
        doc.IssuingAuthority = request.IssuingAuthority;
        doc.AttachmentPath = request.AttachmentPath;
        doc.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
