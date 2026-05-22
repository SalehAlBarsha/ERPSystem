using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeDocuments.Commands;

public class CreateEmployeeDocumentCommand : IRequest<int>
{
    public int EmployeeId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public string? IssuingAuthority { get; set; }
    public string? AttachmentPath { get; set; }
}

public class CreateEmployeeDocumentCommandHandler : IRequestHandler<CreateEmployeeDocumentCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateEmployeeDocumentCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateEmployeeDocumentCommand request, CancellationToken cancellationToken)
    {
        var document = new EmployeeDocument
        {
            EmployeeId = request.EmployeeId,
            DocumentType = request.DocumentType,
            DocumentNumber = request.DocumentNumber,
            IssueDate = request.IssueDate.Date,
            ExpiryDate = request.ExpiryDate.Date,
            IssuingAuthority = request.IssuingAuthority,
            AttachmentPath = request.AttachmentPath,
            CreatedAt = DateTime.UtcNow
        };

        _context.EmployeeDocuments.Add(document);
        await _context.SaveChangesAsync(cancellationToken);

        return document.Id;
    }
}
