using System.Collections.Concurrent;
using System.Threading.Channels;
using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Accounting.JournalEntries.Services;
using ERPSystem.Infrastructure.Data;

namespace ERPSystem.API.BackgroundServices;

public sealed record JournalImportJobRequest(
    string JobId,
    string TempFilePath,
    string OriginalFileName,
    string ImportedBy,
    bool SkipInvalidEntries,
    bool AutoPost = false);

public sealed class JournalImportJobQueue
{
    private readonly Channel<JournalImportJobRequest> _channel =
        Channel.CreateUnbounded<JournalImportJobRequest>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

    private readonly ConcurrentDictionary<string, JournalImportJobStatusDto> _statuses = new();

    public string Enqueue(string tempFilePath, string originalFileName, string importedBy, bool skipInvalidEntries, bool autoPost = false)
    {
        PruneOldJobs();

        var jobId = Guid.NewGuid().ToString("N");
        var initialStatus = new JournalImportJobStatusDto
        {
            JobId = jobId,
            FileName = originalFileName,
            State = "Queued",
            PhaseMessage = "تم استلام الملف بنجاح وجاري إدخاله في طابور المعالجة...",
            ProgressPercent = 1,
            CreatedAtUtc = DateTime.UtcNow
        };

        _statuses[jobId] = initialStatus;
        _channel.Writer.TryWrite(new JournalImportJobRequest(jobId, tempFilePath, originalFileName, importedBy, skipInvalidEntries, autoPost));
        return jobId;
    }

    public JournalImportJobStatusDto? GetStatus(string jobId) =>
        _statuses.TryGetValue(jobId, out var status) ? status : null;

    internal void UpdateStatus(string jobId, JournalImportJobStatusDto status)
    {
        status.JobId = jobId;
        _statuses[jobId] = status;
    }

    internal ChannelReader<JournalImportJobRequest> Reader => _channel.Reader;

    private void PruneOldJobs()
    {
        var cutoff = DateTime.UtcNow.AddHours(-2);
        foreach (var kvp in _statuses)
        {
            if (kvp.Value.IsCompleted && kvp.Value.CompletedAtUtc.HasValue && kvp.Value.CompletedAtUtc.Value < cutoff)
                _statuses.TryRemove(kvp.Key, out _);
        }
    }
}

public sealed class JournalImportBackgroundService : BackgroundService
{
    private readonly JournalImportJobQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JournalImportBackgroundService> _logger;

    public JournalImportBackgroundService(
        JournalImportJobQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<JournalImportBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<ERPDbContext>();
                dbContext.SetCurrentUser(job.ImportedBy);

                var importer = scope.ServiceProvider.GetRequiredService<StreamingJournalEntriesExcelImporter>();

                var finalStatus = await importer.ImportFromFileAsync(
                    job.TempFilePath,
                    job.OriginalFileName,
                    job.ImportedBy,
                    job.SkipInvalidEntries,
                    progress => _queue.UpdateStatus(job.JobId, CloneStatus(job.JobId, progress)),
                    stoppingToken,
                    job.AutoPost);

                _queue.UpdateStatus(job.JobId, CloneStatus(job.JobId, finalStatus));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[JournalImportBackgroundService] فشل معالجة مهمة الاستيراد {JobId}", job.JobId);
                _queue.UpdateStatus(job.JobId, new JournalImportJobStatusDto
                {
                    JobId = job.JobId,
                    FileName = job.OriginalFileName,
                    State = "Failed",
                    PhaseMessage = $"حدث خطأ غير متوقع أثناء المعالجة: {ex.Message}",
                    IsCompleted = true,
                    Success = false,
                    ErrorCount = 1,
                    Errors = new List<string> { ex.Message },
                    CompletedAtUtc = DateTime.UtcNow
                });
            }
            finally
            {
                try
                {
                    if (File.Exists(job.TempFilePath))
                        File.Delete(job.TempFilePath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[JournalImportBackgroundService] تعذر حذف الملف المؤقت {Path}", job.TempFilePath);
                }
            }
        }
    }

    private static JournalImportJobStatusDto CloneStatus(string jobId, JournalImportJobStatusDto src) => new()
    {
        JobId = jobId,
        FileName = src.FileName,
        State = src.State,
        PhaseMessage = src.PhaseMessage,
        ProgressPercent = src.ProgressPercent,
        RowsRead = src.RowsRead,
        TotalGroups = src.TotalGroups,
        ValidEntries = src.ValidEntries,
        EntriesInserted = src.EntriesInserted,
        LinesInserted = src.LinesInserted,
        SkippedEntries = src.SkippedEntries,
        ErrorCount = src.ErrorCount,
        Errors = new List<string>(src.Errors),
        IsCompleted = src.IsCompleted,
        Success = src.Success,
        ElapsedSeconds = src.ElapsedSeconds,
        CreatedAtUtc = src.CreatedAtUtc,
        CompletedAtUtc = src.CompletedAtUtc
    };
}
