using ERPSystem.Application.Accounting.Attachments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AccountingAttachmentsController : ControllerBase
{
    private const long MaxAttachmentBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".webp", ".xlsx", ".xls", ".docx", ".csv"
    };

    private readonly IMediator _mediator;
    private readonly IAuthorizationService _authService;
    private readonly IWebHostEnvironment _env;

    public AccountingAttachmentsController(IMediator mediator, IAuthorizationService authService, IWebHostEnvironment env)
    {
        _mediator = mediator;
        _authService = authService;
        _env = env;
    }

    private string GetStorageDirectory()
    {
        var root = string.IsNullOrWhiteSpace(_env.WebRootPath)
            ? Path.Combine(_env.ContentRootPath, "wwwroot")
            : _env.WebRootPath;
        return Path.Combine(root, "uploads", "accounting-attachments");
    }

    private async Task<bool> CanViewAsync(int? journalEntryId, int? voucherId)
    {
        if (journalEntryId.HasValue)
            return (await _authService.AuthorizeAsync(User, "JournalEntries.View")).Succeeded;
        if (voucherId.HasValue)
            return (await _authService.AuthorizeAsync(User, "ReceiptVouchers.View")).Succeeded
                || (await _authService.AuthorizeAsync(User, "PaymentVouchers.View")).Succeeded;
        return false;
    }

    private async Task<bool> CanEditAsync(int? journalEntryId, int? voucherId)
    {
        if (journalEntryId.HasValue)
            return (await _authService.AuthorizeAsync(User, "JournalEntries.Edit")).Succeeded
                || (await _authService.AuthorizeAsync(User, "JournalEntries.Create")).Succeeded;
        if (voucherId.HasValue)
            return (await _authService.AuthorizeAsync(User, "ReceiptVouchers.Edit")).Succeeded
                || (await _authService.AuthorizeAsync(User, "PaymentVouchers.Edit")).Succeeded
                || (await _authService.AuthorizeAsync(User, "ReceiptVouchers.Create")).Succeeded
                || (await _authService.AuthorizeAsync(User, "PaymentVouchers.Create")).Succeeded;
        return false;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? journalEntryId, [FromQuery] int? voucherId)
    {
        if (!await CanViewAsync(journalEntryId, voucherId)) return Forbid();
        return Ok(await _mediator.Send(new GetAccountingAttachmentsQuery { JournalEntryId = journalEntryId, VoucherId = voucherId }));
    }

    [HttpPost("upload")]
    [RequestSizeLimit(MaxAttachmentBytes)]
    public async Task<IActionResult> Upload(
        [FromForm] IFormFile file,
        [FromForm] int? journalEntryId = null,
        [FromForm] int? voucherId = null,
        [FromForm] string? notes = null,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(journalEntryId, voucherId)) return Forbid();

        if (file == null || file.Length == 0)
            return BadRequest(new { Error = "يرجى اختيار ملف صالح." });
        if (file.Length > MaxAttachmentBytes)
            return BadRequest(new { Error = "حجم الملف يجب ألا يتجاوز 10 ميجابايت." });

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
        if (!AllowedExtensions.Contains(ext))
            return BadRequest(new { Error = "صيغة الملف غير مدعومة. الصيغ المسموحة: PDF, PNG, JPG, WEBP, XLSX, XLS, DOCX, CSV." });

        var dir = GetStorageDirectory();
        Directory.CreateDirectory(dir);

        var storedFileName = $"att-{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(dir, storedFileName);

        try
        {
            await using (var fs = new FileStream(fullPath, FileMode.CreateNew))
            {
                await file.CopyToAsync(fs, cancellationToken);
            }

            var dto = await _mediator.Send(new CreateAccountingAttachmentCommand
            {
                JournalEntryId = journalEntryId,
                VoucherId = voucherId,
                FileName = Path.GetFileName(file.FileName),
                StoredFileName = storedFileName,
                ContentType = file.ContentType ?? "application/octet-stream",
                FileSizeBytes = file.Length,
                Notes = notes
            }, cancellationToken);

            return Ok(dto);
        }
        catch (Exception ex)
        {
            if (System.IO.File.Exists(fullPath))
                try { System.IO.File.Delete(fullPath); } catch { }
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpGet("{id}/download")]
    public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
    {
        try
        {
            var att = await _mediator.Send(new GetAccountingAttachmentByIdQuery { Id = id }, cancellationToken);
            if (!await CanViewAsync(att.JournalEntryId, att.VoucherId)) return Forbid();

            var safeName = Path.GetFileName(att.StoredFileName);
            var fullPath = Path.Combine(GetStorageDirectory(), safeName);
            if (!System.IO.File.Exists(fullPath))
                return NotFound(new { Error = "الملف الفعلي غير موجود على الخادم." });

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return PhysicalFile(fullPath, string.IsNullOrWhiteSpace(att.ContentType) ? "application/octet-stream" : att.ContentType, att.FileName);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { Error = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        try
        {
            var existing = await _mediator.Send(new GetAccountingAttachmentByIdQuery { Id = id }, cancellationToken);
            if (!await CanEditAsync(existing.JournalEntryId, existing.VoucherId)) return Forbid();

            var deleted = await _mediator.Send(new DeleteAccountingAttachmentCommand { Id = id }, cancellationToken);
            var fullPath = Path.Combine(GetStorageDirectory(), Path.GetFileName(deleted.StoredFileName));
            if (System.IO.File.Exists(fullPath))
                try { System.IO.File.Delete(fullPath); } catch { }

            return Ok(new { Success = true });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { Error = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message }); }
    }
}
