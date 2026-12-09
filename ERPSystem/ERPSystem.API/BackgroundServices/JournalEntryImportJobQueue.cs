using System.Collections.Concurrent;
using System.Threading.Channels;
using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Common.Excel;
using MediatR;

namespace ERPSystem.API.BackgroundServices;

public sealed record JournalEntryImportJobSnapshot(
    Guid JobId,
    string Status,
    string Stage,
    int TotalRows,
    int ProcessedRows,
    int TotalEntries,
    int ProcessedEntries,
    ExcelImportResult? Result,
    string? Error);

public sealed class JournalEntryImportJobQueue : BackgroundService
{
    private readonly Channel<ImportRequest> _queue = Channel.CreateBounded<ImportRequest>(
        new BoundedChannelOptions(3)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
    private readonly ConcurrentDictionary<Guid, JobState> _jobs = new();
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JournalEntryImportJobQueue> _logger;

    public JournalEntryImportJobQueue(
        IServiceScopeFactory scopeFactory,
        ILogger<JournalEntryImportJobQueue> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public Guid Enqueue(byte[] fileContent, string fileName, string requestedBy)
    {
        RemoveExpiredJobs();

        var jobId = Guid.NewGuid();
        var job = new JobState(requestedBy);
        if (!_jobs.TryAdd(jobId, job))
            throw new InvalidOperationException("تعذر إنشاء مهمة استيراد القيود.");

        if (!_queue.Writer.TryWrite(new ImportRequest(jobId, fileContent, fileName, requestedBy)))
        {
            _jobs.TryRemove(jobId, out _);
            throw new InvalidOperationException("هناك عمليات استيراد أخرى قيد الانتظار. يرجى المحاولة لاحقًا.");
        }

        return jobId;
    }

    public bool TryGetSnapshot(Guid jobId, string requestedBy, out JournalEntryImportJobSnapshot? snapshot)
    {
        snapshot = null;
        if (!_jobs.TryGetValue(jobId, out var job) ||
            !string.Equals(job.RequestedBy, requestedBy, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        snapshot = job.GetSnapshot(jobId);
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            await ProcessImportAsync(request, stoppingToken);
        }
    }

    private async Task ProcessImportAsync(ImportRequest request, CancellationToken cancellationToken)
    {
        var job = _jobs[request.JobId];
        job.Update(status: "Running", stage: "تحليل ملف Excel والتحقق من القيود");

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var lines = await mediator.Send(new ParseJournalEntriesExcelCommand
            {
                FileName = request.FileName,
                FileContent = request.FileContent
            }, cancellationToken);

            var totalEntries = lines
                .Where(line => !string.IsNullOrWhiteSpace(line.GroupKey))
                .Select(line => line.GroupKey.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            job.Update(totalRows: lines.Count, totalEntries: totalEntries);

            var invalidLines = lines.Where(line => !line.IsValid).ToList();
            if (invalidLines.Count > 0)
            {
                var result = new ExcelImportResult
                {
                    Success = false,
                    TotalRows = lines.Count,
                    SkippedCount = invalidLines.Count,
                    Errors = invalidLines
                        .SelectMany(line => line.ValidationErrors)
                        .Distinct()
                        .Take(50)
                        .ToList()
                };
                job.Finish("Failed", "فشل التحقق من الملف", result);
                return;
            }

            job.Update(stage: "حفظ القيود في قاعدة البيانات");
            var importResult = await mediator.Send(new ImportJournalEntriesBulkCommand
            {
                Lines = lines,
                FileName = request.FileName,
                ImportedBy = request.RequestedBy,
                ProgressCallback = (processedEntries, processedRows) =>
                    job.Update(processedRows: processedRows, processedEntries: processedEntries)
            }, cancellationToken);

            job.Finish(
                importResult.Success ? "Completed" : "Failed",
                importResult.Success ? "اكتمل الاستيراد" : "انتهى الاستيراد مع أخطاء",
                importResult);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            job.Fail("توقف استيراد القيود بسبب إيقاف الخدمة.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Journal entry import job {JobId} failed.", request.JobId);
            job.Fail(ex.Message);
        }
    }

    private void RemoveExpiredJobs()
    {
        var expiration = DateTimeOffset.UtcNow.AddHours(-24);
        foreach (var (jobId, job) in _jobs)
        {
            if (job.UpdatedAt < expiration && job.IsFinished)
                _jobs.TryRemove(jobId, out _);
        }
    }

    private sealed record ImportRequest(Guid JobId, byte[] FileContent, string FileName, string RequestedBy);

    private sealed class JobState
    {
        private readonly object _lock = new();
        private string _status = "Queued";
        private string _stage = "في قائمة الانتظار";
        private int _totalRows;
        private int _processedRows;
        private int _totalEntries;
        private int _processedEntries;
        private ExcelImportResult? _result;
        private string? _error;

        public JobState(string requestedBy)
        {
            RequestedBy = requestedBy;
            UpdatedAt = DateTimeOffset.UtcNow;
        }

        public string RequestedBy { get; }
        public DateTimeOffset UpdatedAt { get; private set; }
        public bool IsFinished
        {
            get
            {
                lock (_lock)
                    return _status is "Completed" or "Failed";
            }
        }

        public void Update(
            string? status = null,
            string? stage = null,
            int? totalRows = null,
            int? processedRows = null,
            int? totalEntries = null,
            int? processedEntries = null)
        {
            lock (_lock)
            {
                if (status != null) _status = status;
                if (stage != null) _stage = stage;
                if (totalRows.HasValue) _totalRows = totalRows.Value;
                if (processedRows.HasValue) _processedRows = processedRows.Value;
                if (totalEntries.HasValue) _totalEntries = totalEntries.Value;
                if (processedEntries.HasValue) _processedEntries = processedEntries.Value;
                UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        public void Finish(string status, string stage, ExcelImportResult result)
        {
            lock (_lock)
            {
                _status = status;
                _stage = stage;
                _result = result;
                UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        public void Fail(string error)
        {
            lock (_lock)
            {
                _status = "Failed";
                _stage = "فشل الاستيراد";
                _error = error;
                UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        public JournalEntryImportJobSnapshot GetSnapshot(Guid jobId)
        {
            lock (_lock)
            {
                return new JournalEntryImportJobSnapshot(
                    jobId,
                    _status,
                    _stage,
                    _totalRows,
                    _processedRows,
                    _totalEntries,
                    _processedEntries,
                    _result,
                    _error);
            }
        }
    }
}
