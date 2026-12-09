using System.Data;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Infrastructure.Services;

public sealed class SqlBulkJournalEntryInserter : IJournalEntryBulkInserter
{
    private const int EntryChunkSize = 25_000;
    private const int EntryBulkBatchSize = 10_000;
    private const int LineBulkBatchSize = 20_000;

    private readonly ERPDbContext _context;

    public SqlBulkJournalEntryInserter(ERPDbContext context)
    {
        _context = context;
    }

    public async Task<JournalBulkInsertResult> BulkInsertAsync(
        IReadOnlyList<JournalEntry> entries,
        Action<int, int>? onBatchInserted = null,
        CancellationToken cancellationToken = default)
    {
        if (entries.Count == 0)
            return new JournalBulkInsertResult();

        if (!_context.Database.IsSqlServer())
        {
            return await InsertWithEfCoreFallbackAsync(entries, onBatchInserted, cancellationToken);
        }

        var conn = (SqlConnection)_context.Database.GetDbConnection();
        bool shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose)
            await conn.OpenAsync(cancellationToken);

        int totalEntriesInserted = 0;
        int totalLinesInserted = 0;

        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(cancellationToken);
        try
        {
            for (int offset = 0; offset < entries.Count; offset += EntryChunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int count = Math.Min(EntryChunkSize, entries.Count - offset);

                // 1. Capture current MAX(Id) inside the transaction before bulk insert
                int maxIdBefore;
                await using (var maxCmd = new SqlCommand("SELECT ISNULL(MAX(Id), 0) FROM [dbo].[JournalEntries]", conn, tx)
                {
                    CommandTimeout = 0
                })
                {
                    maxIdBefore = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(cancellationToken));
                }

                // 2. Bulk copy JournalEntries chunk
                using (var entryTable = BuildEntriesDataTable(entries, offset, count))
                using (var entryBulk = new SqlBulkCopy(conn, SqlBulkCopyOptions.CheckConstraints, tx)
                {
                    DestinationTableName = "[dbo].[JournalEntries]",
                    BatchSize = EntryBulkBatchSize,
                    BulkCopyTimeout = 0
                })
                {
                    foreach (DataColumn col in entryTable.Columns)
                        entryBulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);

                    await entryBulk.WriteToServerAsync(entryTable, cancellationToken);
                }

                // 3. Fetch generated Identity Ids for the inserted chunk in one indexed range scan
                var idByEntryNumber = new Dictionary<string, int>(count, StringComparer.OrdinalIgnoreCase);
                await using (var lookupCmd = new SqlCommand(
                    "SELECT Id, EntryNumber FROM [dbo].[JournalEntries] WHERE Id > @MaxId", conn, tx)
                {
                    CommandTimeout = 0
                })
                {
                    lookupCmd.Parameters.Add("@MaxId", SqlDbType.Int).Value = maxIdBefore;
                    await using var reader = await lookupCmd.ExecuteReaderAsync(cancellationToken);
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var id = reader.GetInt32(0);
                        var entryNum = reader.GetString(1);
                        idByEntryNumber[entryNum] = id;
                    }
                }

                // 4. Bulk copy JournalEntryLines for this chunk
                int chunkLines = 0;
                using (var lineTable = BuildLinesDataTable(entries, offset, count, idByEntryNumber, out chunkLines))
                using (var lineBulk = new SqlBulkCopy(conn, SqlBulkCopyOptions.CheckConstraints, tx)
                {
                    DestinationTableName = "[dbo].[JournalEntryLines]",
                    BatchSize = LineBulkBatchSize,
                    BulkCopyTimeout = 0
                })
                {
                    foreach (DataColumn col in lineTable.Columns)
                        lineBulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);

                    await lineBulk.WriteToServerAsync(lineTable, cancellationToken);
                }

                totalEntriesInserted += count;
                totalLinesInserted += chunkLines;
                onBatchInserted?.Invoke(totalEntriesInserted, totalLinesInserted);
            }

            await tx.CommitAsync(cancellationToken);

            return new JournalBulkInsertResult
            {
                EntriesInserted = totalEntriesInserted,
                LinesInserted = totalLinesInserted
            };
        }
        catch
        {
            try { await tx.RollbackAsync(CancellationToken.None); } catch { /* ignore rollback error */ }
            throw;
        }
        finally
        {
            if (shouldClose && conn.State == ConnectionState.Open)
                await conn.CloseAsync();
        }
    }

    private async Task<JournalBulkInsertResult> InsertWithEfCoreFallbackAsync(
        IReadOnlyList<JournalEntry> entries,
        Action<int, int>? onBatchInserted,
        CancellationToken cancellationToken)
    {
        bool previousAutoDetect = _context.ChangeTracker.AutoDetectChangesEnabled;
        _context.ChangeTracker.AutoDetectChangesEnabled = false;
        int totalEntries = 0;
        int totalLines = 0;
        const int chunkSize = 2000;

        try
        {
            for (int offset = 0; offset < entries.Count; offset += chunkSize)
            {
                int count = Math.Min(chunkSize, entries.Count - offset);
                var slice = new List<JournalEntry>(count);
                int sliceLines = 0;
                for (int i = 0; i < count; i++)
                {
                    var e = entries[offset + i];
                    slice.Add(e);
                    sliceLines += e.Lines.Count;
                }

                _context.JournalEntries.AddRange(slice);
                await _context.SaveChangesAsync(cancellationToken);
                _context.ChangeTracker.Clear();

                totalEntries += count;
                totalLines += sliceLines;
                onBatchInserted?.Invoke(totalEntries, totalLines);
            }

            return new JournalBulkInsertResult
            {
                EntriesInserted = totalEntries,
                LinesInserted = totalLines
            };
        }
        finally
        {
            _context.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }
    }

    private static DataTable BuildEntriesDataTable(IReadOnlyList<JournalEntry> entries, int offset, int count)
    {
        var dt = new DataTable();
        dt.Columns.Add("EntryNumber", typeof(string));
        dt.Columns.Add("EntryDate", typeof(DateTime));
        dt.Columns.Add("Description", typeof(string));
        dt.Columns.Add("Reference", typeof(string));
        dt.Columns.Add("Status", typeof(int));
        dt.Columns.Add("FiscalPeriodId", typeof(int));
        dt.Columns.Add("CurrencyId", typeof(int));
        dt.Columns.Add("ExchangeRate", typeof(decimal));
        dt.Columns.Add("PostedAt", typeof(DateTime));
        dt.Columns.Add("PostedBy", typeof(string));
        dt.Columns.Add("ReversedFromEntryId", typeof(int));
        dt.Columns.Add("IsReversal", typeof(bool));
        dt.Columns.Add("CreatedBy", typeof(string));
        dt.Columns.Add("CreatedAt", typeof(DateTime));
        dt.Columns.Add("UpdatedBy", typeof(string));
        dt.Columns.Add("UpdatedAt", typeof(DateTime));

        for (int i = 0; i < count; i++)
        {
            var e = entries[offset + i];
            dt.Rows.Add(
                e.EntryNumber,
                e.EntryDate,
                e.Description,
                (object?)e.Reference ?? DBNull.Value,
                (int)e.Status,
                e.FiscalPeriodId,
                e.CurrencyId,
                e.ExchangeRate,
                (object?)e.PostedAt ?? DBNull.Value,
                (object?)e.PostedBy ?? DBNull.Value,
                (object?)e.ReversedFromEntryId ?? DBNull.Value,
                e.IsReversal,
                (object?)e.CreatedBy ?? DBNull.Value,
                e.CreatedAt,
                (object?)e.UpdatedBy ?? DBNull.Value,
                (object?)e.UpdatedAt ?? DBNull.Value);
        }

        return dt;
    }

    private static DataTable BuildLinesDataTable(
        IReadOnlyList<JournalEntry> entries,
        int offset,
        int count,
        Dictionary<string, int> idByEntryNumber,
        out int totalLines)
    {
        var dt = new DataTable();
        dt.Columns.Add("JournalEntryId", typeof(int));
        dt.Columns.Add("AccountId", typeof(int));
        dt.Columns.Add("DebitAmount", typeof(decimal));
        dt.Columns.Add("CreditAmount", typeof(decimal));
        dt.Columns.Add("BaseDebitAmount", typeof(decimal));
        dt.Columns.Add("BaseCreditAmount", typeof(decimal));
        dt.Columns.Add("Description", typeof(string));
        dt.Columns.Add("LineOrder", typeof(int));
        dt.Columns.Add("CostCenterId", typeof(int));
        dt.Columns.Add("CustomerId", typeof(int));
        dt.Columns.Add("VendorId", typeof(int));

        totalLines = 0;
        for (int i = 0; i < count; i++)
        {
            var e = entries[offset + i];
            if (!idByEntryNumber.TryGetValue(e.EntryNumber, out int entryId))
                throw new InvalidOperationException($"تعذر استرجاع المعرف للقيود المدخلة ({e.EntryNumber}).");
            e.Id = entryId;

            foreach (var line in e.Lines)
            {
                dt.Rows.Add(
                    entryId,
                    line.AccountId,
                    line.DebitAmount,
                    line.CreditAmount,
                    line.BaseDebitAmount,
                    line.BaseCreditAmount,
                    (object?)line.Description ?? DBNull.Value,
                    line.LineOrder,
                    (object?)line.CostCenterId ?? DBNull.Value,
                    (object?)line.CustomerId ?? DBNull.Value,
                    (object?)line.VendorId ?? DBNull.Value);
                totalLines++;
            }
        }

        return dt;
    }
}
