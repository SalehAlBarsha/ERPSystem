using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Attachments;

public class AccountingAttachmentDto
{
    public int Id { get; set; }
    public int? JournalEntryId { get; set; }
    public int? VoucherId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? Notes { get; set; }
    public string? UploadedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AccountingAttachmentDownloadResult
{
    public string FileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int? JournalEntryId { get; set; }
    public int? VoucherId { get; set; }
}

public class GetAccountingAttachmentsQuery : IRequest<List<AccountingAttachmentDto>>
{
    public int? JournalEntryId { get; set; }
    public int? VoucherId { get; set; }
}

public class GetAccountingAttachmentsQueryHandler : IRequestHandler<GetAccountingAttachmentsQuery, List<AccountingAttachmentDto>>
{
    private readonly IERPDbContext _context;
    public GetAccountingAttachmentsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<AccountingAttachmentDto>> Handle(GetAccountingAttachmentsQuery request, CancellationToken cancellationToken)
    {
        if (!request.JournalEntryId.HasValue && !request.VoucherId.HasValue)
            return new List<AccountingAttachmentDto>();

        var q = _context.AccountingAttachments.AsNoTracking().AsQueryable();

        if (request.JournalEntryId.HasValue)
            q = q.Where(a => a.JournalEntryId == request.JournalEntryId.Value);
        if (request.VoucherId.HasValue)
            q = q.Where(a => a.VoucherId == request.VoucherId.Value);

        return await q
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AccountingAttachmentDto
            {
                Id = a.Id,
                JournalEntryId = a.JournalEntryId,
                VoucherId = a.VoucherId,
                FileName = a.FileName,
                ContentType = a.ContentType,
                FileSizeBytes = a.FileSizeBytes,
                Notes = a.Notes,
                UploadedBy = a.UploadedBy,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }
}

public class GetAccountingAttachmentByIdQuery : IRequest<AccountingAttachmentDownloadResult>
{
    public int Id { get; set; }
}

public class GetAccountingAttachmentByIdQueryHandler : IRequestHandler<GetAccountingAttachmentByIdQuery, AccountingAttachmentDownloadResult>
{
    private readonly IERPDbContext _context;
    public GetAccountingAttachmentByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<AccountingAttachmentDownloadResult> Handle(GetAccountingAttachmentByIdQuery request, CancellationToken cancellationToken)
    {
        var att = await _context.AccountingAttachments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new KeyNotFoundException("المرفق غير موجود.");

        return new AccountingAttachmentDownloadResult
        {
            FileName = att.FileName,
            StoredFileName = att.StoredFileName,
            ContentType = att.ContentType,
            JournalEntryId = att.JournalEntryId,
            VoucherId = att.VoucherId
        };
    }
}

public class CreateAccountingAttachmentCommand : IRequest<AccountingAttachmentDto>
{
    public int? JournalEntryId { get; set; }
    public int? VoucherId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? Notes { get; set; }
}

public class CreateAccountingAttachmentCommandHandler : IRequestHandler<CreateAccountingAttachmentCommand, AccountingAttachmentDto>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public CreateAccountingAttachmentCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<AccountingAttachmentDto> Handle(CreateAccountingAttachmentCommand request, CancellationToken cancellationToken)
    {
        if (request.JournalEntryId.HasValue == request.VoucherId.HasValue)
            throw new Exception("يجب ربط المرفق إما بقيد يومية أو بسند قبض/صرف.");

        if (string.IsNullOrWhiteSpace(request.FileName) || string.IsNullOrWhiteSpace(request.StoredFileName))
            throw new Exception("بيانات الملف المرفق غير مكتملة.");

        if (request.JournalEntryId.HasValue)
        {
            bool exists = await _context.JournalEntries.AsNoTracking().AnyAsync(j => j.Id == request.JournalEntryId.Value, cancellationToken);
            if (!exists) throw new Exception("القيد غير موجود.");
        }
        else if (request.VoucherId.HasValue)
        {
            bool exists = await _context.Vouchers.AsNoTracking().AnyAsync(v => v.Id == request.VoucherId.Value, cancellationToken);
            if (!exists) throw new Exception("السند غير موجود.");
        }

        var att = new AccountingAttachment
        {
            JournalEntryId = request.JournalEntryId,
            VoucherId = request.VoucherId,
            FileName = Path.GetFileName(request.FileName).Trim(),
            StoredFileName = Path.GetFileName(request.StoredFileName).Trim(),
            ContentType = string.IsNullOrWhiteSpace(request.ContentType) ? "application/octet-stream" : request.ContentType.Trim(),
            FileSizeBytes = request.FileSizeBytes,
            Notes = request.Notes?.Trim(),
            UploadedBy = _currentUserService?.Username ?? "System",
            CreatedAt = DateTime.UtcNow
        };

        _context.AccountingAttachments.Add(att);
        await _context.SaveChangesAsync(cancellationToken);

        return new AccountingAttachmentDto
        {
            Id = att.Id,
            JournalEntryId = att.JournalEntryId,
            VoucherId = att.VoucherId,
            FileName = att.FileName,
            ContentType = att.ContentType,
            FileSizeBytes = att.FileSizeBytes,
            Notes = att.Notes,
            UploadedBy = att.UploadedBy,
            CreatedAt = att.CreatedAt
        };
    }
}

public class DeleteAccountingAttachmentCommand : IRequest<AccountingAttachmentDownloadResult>
{
    public int Id { get; set; }
}

public class DeleteAccountingAttachmentCommandHandler : IRequestHandler<DeleteAccountingAttachmentCommand, AccountingAttachmentDownloadResult>
{
    private readonly IERPDbContext _context;
    public DeleteAccountingAttachmentCommandHandler(IERPDbContext context) => _context = context;

    public async Task<AccountingAttachmentDownloadResult> Handle(DeleteAccountingAttachmentCommand request, CancellationToken cancellationToken)
    {
        var att = await _context.AccountingAttachments
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new KeyNotFoundException("المرفق غير موجود.");

        var info = new AccountingAttachmentDownloadResult
        {
            FileName = att.FileName,
            StoredFileName = att.StoredFileName,
            ContentType = att.ContentType,
            JournalEntryId = att.JournalEntryId,
            VoucherId = att.VoucherId
        };

        _context.AccountingAttachments.Remove(att);
        await _context.SaveChangesAsync(cancellationToken);
        return info;
    }
}
