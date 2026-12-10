using System.Data.Common;

namespace Themia.ETax.Data;

/// <summary>What one purge may touch: the named source events of one seller, and the retention period they must be past.</summary>
public sealed record RetentionPurgeRequest
{
    /// <summary>The seller (for certificates, the payer) whose rows are meant. No other seller's row is read or deleted.</summary>
    public required string SellerId { get; init; }

    /// <summary>
    /// The source events to purge, 1 to <see cref="TaxDocumentRetentionPurge.MaxSourceEvents"/>. The purge never selects by age alone: an event
    /// under legal hold is protected by leaving it out, under the app's own lock in the same transaction.
    /// </summary>
    public required IReadOnlyList<string> SourceEventIds { get; init; }

    /// <summary>The retention period in years, at least <see cref="TaxDocumentRetentionPurge.MinimumRetentionYears"/>. There is no default.</summary>
    public required int RetentionYears { get; init; }

    /// <summary>Today in the app's own time zone. A row is old enough when its issue date is before this date minus <see cref="RetentionYears"/>.</summary>
    public required DateOnly AsOf { get; init; }
}

/// <summary>Why a source event is not purged. One reason keeps the whole event, all revisions of it.</summary>
public enum RetentionPurgeSkipReason
{
    /// <summary>A revision is not older than the cutoff.</summary>
    TooRecent = 1,

    /// <summary>A tax document was issued but never sent or cancelled.</summary>
    NotSent = 2,

    /// <summary>A row has no issue date.</summary>
    NoIssueDate = 3,

    /// <summary>A row outside the purge points at one of the event's rows as its replacement.</summary>
    LinkedOutside = 4,
}

/// <summary>A source event the purge keeps.</summary>
/// <param name="SourceEventId">The source event.</param>
/// <param name="Reason">Why it is kept.</param>
public sealed record RetentionPurgeSkip(string SourceEventId, RetentionPurgeSkipReason Reason);

/// <summary>What a purge would delete and what it keeps.</summary>
/// <param name="RowIds">The ids of the rows that can be deleted, locked until the transaction ends.</param>
/// <param name="Skipped">The source events that are kept, with the reason. An unknown or already purged event appears in neither list.</param>
public sealed record RetentionPurgePlan(IReadOnlyList<Guid> RowIds, IReadOnlyList<RetentionPurgeSkip> Skipped);

/// <summary>
/// Deletes tax documents whose legal retention period has passed. The table must have opted in with
/// <see cref="TaxDocumentGuards.ApplyRetentionPurge"/>. PostgreSQL only. Both calls run in the caller's transaction:
/// lock the app's legal-hold rows, call <see cref="CountAsync"/>, delete the app's own rows that reference the returned ids (render evidence),
/// call <see cref="PurgeAsync"/> with those ids, commit.
/// </summary>
public static class TaxDocumentRetentionPurge
{
    /// <summary>The shortest retention period accepted: five years, the legal minimum for tax documents in Thailand.</summary>
    public const int MinimumRetentionYears = 5;

    /// <summary>The most source events one request may name.</summary>
    public const int MaxSourceEvents = 500;

    /// <summary>Locks the named events' rows and reports what can be deleted. Writes nothing.</summary>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="map">The table.</param>
    /// <param name="request">What to purge.</param>
    /// <param name="ct">Cancellation token.</param>
    public static async Task<RetentionPurgePlan> CountAsync(
        DbTransaction transaction, TaxDocumentTableMap map, RetentionPurgeRequest request, CancellationToken ct = default)
    {
        Validate(transaction, map, request);
        var rows = await LockRowsAsync(transaction, map, request, ct).ConfigureAwait(false);

        var skipped = new Dictionary<string, RetentionPurgeSkipReason>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Reason is { } reason)
                skipped.TryAdd(row.SourceEventId, reason);
        }

        // Skipping an event can leave one of its rows pointing at another event's row, so repeat until nothing changes.
        while (true)
        {
            var ids = rows.Where(r => !skipped.ContainsKey(r.SourceEventId)).Select(r => r.Id).ToArray();
            var linked = ids.Length == 0 ? [] : await ReferencedFromOutsideAsync(transaction, map, ids, ct).ConfigureAwait(false);
            if (linked.Count == 0)
                return new RetentionPurgePlan(ids, [.. skipped.Select(s => new RetentionPurgeSkip(s.Key, s.Value))]);

            foreach (var row in rows.Where(r => linked.Contains(r.Id)))
                skipped.TryAdd(row.SourceEventId, RetentionPurgeSkipReason.LinkedOutside);
        }
    }

    /// <summary>
    /// Deletes the rows <see cref="CountAsync"/> returned, in the same transaction. The database writes one audit row for each.
    /// </summary>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="map">The table.</param>
    /// <param name="request">The request <see cref="CountAsync"/> was given.</param>
    /// <param name="expectedRowIds">The ids <see cref="CountAsync"/> returned.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of rows deleted.</returns>
    /// <exception cref="InvalidOperationException">
    /// The eligible rows are no longer the expected ones. Nothing is deleted; roll the transaction back, so that rows the app already deleted
    /// for them return.
    /// </exception>
    public static async Task<int> PurgeAsync(
        DbTransaction transaction, TaxDocumentTableMap map, RetentionPurgeRequest request, IReadOnlyCollection<Guid> expectedRowIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(expectedRowIds);
        var plan = await CountAsync(transaction, map, request, ct).ConfigureAwait(false);
        if (!plan.RowIds.ToHashSet().SetEquals(expectedRowIds))
            throw new InvalidOperationException("The rows that can be purged changed since they were counted. Roll the transaction back.");
        if (plan.RowIds.Count == 0)
            return 0;

        var cutoff = Cutoff(request).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await SetCutoffAsync(transaction, cutoff, ct).ConfigureAwait(false);

        await using var delete = Command(
            transaction, $"DELETE FROM {map.QualifiedTable} WHERE {TaxDocumentTableMap.Quote(map.IdColumn)} = ANY(@ids)",
            ("ids", plan.RowIds.ToArray()));
        var deleted = await delete.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        // Not the caller's token: a cancellation here would leave the transaction usable with deletes still allowed.
        await SetCutoffAsync(transaction, string.Empty, CancellationToken.None).ConfigureAwait(false);
        return deleted == plan.RowIds.Count
            ? deleted
            : throw new InvalidOperationException("The database did not delete every counted row. Roll the transaction back.");
    }

    private sealed record Row(Guid Id, string SourceEventId, RetentionPurgeSkipReason? Reason);

    private static DateOnly Cutoff(RetentionPurgeRequest request) => request.AsOf.AddYears(-request.RetentionYears);

    private static void Validate(DbTransaction transaction, TaxDocumentTableMap map, RetentionPurgeRequest request)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SellerId);
        ArgumentNullException.ThrowIfNull(request.SourceEventIds);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.RetentionYears, MinimumRetentionYears);
        if (request.SourceEventIds.Count is 0 or > MaxSourceEvents)
            throw new ArgumentException($"Name 1 to {MaxSourceEvents} source events.", nameof(request));
        map.Validate();
    }

    // FOR UPDATE in id order: two purges of the same events queue instead of deadlocking, and nothing changes between count and delete.
    private static async Task<List<Row>> LockRowsAsync(
        DbTransaction transaction, TaxDocumentTableMap map, RetentionPurgeRequest request, CancellationToken ct)
    {
        string Q(string name) => TaxDocumentTableMap.Quote(name);
        var sent = TaxDocumentTableMap.Literal(map.SentStateValue, nameof(map.SentStateValue));
        var cancelled = TaxDocumentTableMap.Literal(map.CancelledStateValue, nameof(map.CancelledStateValue));
        var sql = $"""
            SELECT {Q(map.IdColumn)}, CAST({Q(map.SourceEventIdColumn)} AS text),
                   {Q(map.IssueDateColumn)} IS NULL,
                   COALESCE({Q(map.IssueDateColumn)} < @cutoff, FALSE),
                   {Q(map.SnapshotJsonColumn)} IS NULL OR COALESCE({Q(map.StateColumn)} IN ({sent}, {cancelled}), FALSE)
              FROM {map.QualifiedTable}
             WHERE CAST({Q(map.SellerIdColumn)} AS text) = @seller AND CAST({Q(map.SourceEventIdColumn)} AS text) = ANY(@sources)
             ORDER BY {Q(map.IdColumn)}
               FOR UPDATE
            """;
        await using var command = Command(
            transaction, sql, ("seller", request.SellerId), ("sources", request.SourceEventIds.ToArray()), ("cutoff", Cutoff(request)));
        await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var rows = new List<Row>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            RetentionPurgeSkipReason? reason =
                reader.GetBoolean(2) ? RetentionPurgeSkipReason.NoIssueDate
                : !reader.GetBoolean(3) ? RetentionPurgeSkipReason.TooRecent
                : !reader.GetBoolean(4) ? RetentionPurgeSkipReason.NotSent
                : null;
            rows.Add(new Row(reader.GetGuid(0), reader.GetString(1), reason));
        }

        return rows;
    }

    private static async Task<HashSet<Guid>> ReferencedFromOutsideAsync(
        DbTransaction transaction, TaxDocumentTableMap map, Guid[] ids, CancellationToken ct)
    {
        var replacedBy = TaxDocumentTableMap.Quote(map.ReplacedByColumn);
        await using var command = Command(
            transaction,
            $"SELECT {replacedBy} FROM {map.QualifiedTable} WHERE {replacedBy} = ANY(@ids) AND NOT ({TaxDocumentTableMap.Quote(map.IdColumn)} = ANY(@ids))",
            ("ids", ids));
        await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);

        var linked = new HashSet<Guid>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
            linked.Add(reader.GetGuid(0));
        return linked;
    }

    // set_config(..., true) lasts only until the transaction ends.
    private static async Task SetCutoffAsync(DbTransaction transaction, string value, CancellationToken ct)
    {
        await using var command = Command(
            transaction, $"SELECT set_config('{PostgresTaxDocumentGuardSql.PurgeSetting}', @value, true)", ("value", value));
        await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static DbCommand Command(DbTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        var connection = transaction.Connection
            ?? throw new ArgumentException("The transaction has already ended.", nameof(transaction));
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        return command;
    }
}
