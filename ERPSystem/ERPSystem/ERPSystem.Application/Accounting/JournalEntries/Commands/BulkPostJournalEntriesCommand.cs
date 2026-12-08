using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class BulkPostJournalEntriesCommand : IRequest<BulkPostJournalEntriesResult>
{
    public List<int> EntryIds { get; set; } = new();
}

public class BulkPostJournalEntriesResult
{
    public int PostedCount { get; set; }
    public int FailedCount { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class BulkPostJournalEntriesCommandHandler : IRequestHandler<BulkPostJournalEntriesCommand, BulkPostJournalEntriesResult>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;
    private readonly ILogger<BulkPostJournalEntriesCommandHandler>? _logger;

    public BulkPostJournalEntriesCommandHandler(
        IERPDbContext context,
        ICurrentUserService? currentUserService = null,
        ILogger<BulkPostJournalEntriesCommandHandler>? logger = null)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<BulkPostJournalEntriesResult> Handle(BulkPostJournalEntriesCommand request, CancellationToken cancellationToken)
    {
        var result = new BulkPostJournalEntriesResult();
        var ids = request.EntryIds?.Distinct().ToList() ?? new List<int>();
        if (!ids.Any())
        {
            result.Errors.Add("يرجى تحديد قيد واحد على الأقل للترحيل.");
            return result;
        }

        var postHandler = new PostJournalEntryCommandHandler(_context, _currentUserService);

        foreach (var id in ids)
        {
            try
            {
                await postHandler.Handle(new PostJournalEntryCommand { Id = id }, cancellationToken);
                result.PostedCount++;
            }
            catch (Exception ex)
            {
                result.FailedCount++;
                result.Errors.Add($"القيد #{id}: {ex.Message}");
                _logger?.LogWarning(ex, "BulkPost failed for JournalEntry {EntryId}", id);
            }
        }

        return result;
    }
}
