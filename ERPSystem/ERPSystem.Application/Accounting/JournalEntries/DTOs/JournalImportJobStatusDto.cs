namespace ERPSystem.Application.Accounting.JournalEntries.DTOs;

public sealed class JournalImportJobStartResponse
{
    public string JobId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public sealed class JournalImportJobStatusDto
{
    public string JobId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string State { get; set; } = "Queued"; // Queued, Reading, Validating, Inserting, Completed, Failed
    public string PhaseMessage { get; set; } = "في انتظار بدء المعالجة...";
    public int ProgressPercent { get; set; }
    public int RowsRead { get; set; }
    public int TotalGroups { get; set; }
    public int ValidEntries { get; set; }
    public int EntriesInserted { get; set; }
    public int LinesInserted { get; set; }
    public int SkippedEntries { get; set; }
    public int ErrorCount { get; set; }
    public List<string> Errors { get; set; } = new();
    public bool IsCompleted { get; set; }
    public bool Success { get; set; }
    public double ElapsedSeconds { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}
