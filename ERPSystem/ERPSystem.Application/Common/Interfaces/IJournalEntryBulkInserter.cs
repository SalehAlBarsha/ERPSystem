using ERPSystem.Domain.Accounting.Entities;

namespace ERPSystem.Application.Common.Interfaces;

public sealed class JournalBulkInsertResult
{
    public int EntriesInserted { get; set; }
    public int LinesInserted { get; set; }
}

public interface IJournalEntryBulkInserter
{
    /// <summary>
    /// High-throughput bulk insert of JournalEntries and their JournalEntryLines.
    /// Uses SqlBulkCopy on SQL Server (handling 500,000+ rows in seconds) with an
    /// EF Core chunked fallback for non-SQL Server providers (e.g., InMemory tests).
    /// </summary>
    Task<JournalBulkInsertResult> BulkInsertAsync(
        IReadOnlyList<JournalEntry> entries,
        Action<int, int>? onBatchInserted = null,
        CancellationToken cancellationToken = default);
}
