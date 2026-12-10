using Npgsql;
using Xunit;

namespace Themia.ETax.Data.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class RetentionPurgeTests(PostgresFixture postgres)
{
    private const string IntegrityViolation = "23000";
    private const string Seller = "seller-1";
    private const int Years = 7;

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly DateOnly Cutoff = Today.AddYears(-Years);
    private static readonly DateOnly Old = Cutoff.AddDays(-30);

    private async Task<TaxDocumentDb> PurgeDbAsync(int floor = Years)
    {
        var db = new TaxDocumentDb(await postgres.CreateDatabaseAsync());
        await db.CreateTableAsync();
        await db.RunAsync(PostgresTaxDocumentGuardSql.Immutability(TaxDocumentDb.Map()));
        await db.RunAsync(PostgresTaxDocumentGuardSql.SameSellerKey(TaxDocumentDb.Map()));
        await db.RunAsync(PostgresTaxDocumentGuardSql.RetentionPurge(TaxDocumentDb.Map(), floor));
        return db;
    }

    private static async Task<Guid> InsertAsync(
        TaxDocumentDb db, string source, DateOnly? issued, int state = TaxDocumentDb.Sent, int revision = 1, string seller = Seller,
        Guid? replacedBy = null, bool legacy = false)
    {
        var id = Guid.NewGuid();
        await db.ExecuteAsync($"""
            INSERT INTO tax_documents (id, kind, source_event_id, revision, seller_id, document_number, issue_date, snapshot_json, state,
                                       replaced_by_document_id)
            VALUES ('{id}', 1, '{source}', {revision}, '{seller}', 'TAX-{id:N}', {(issued is { } d ? $"DATE '{d:yyyy-MM-dd}'" : "NULL")},
                    {(legacy ? "NULL" : "'x'")}, {state}, {(replacedBy is { } r ? $"'{r}'" : "NULL")})
            """);
        return id;
    }

    private static RetentionPurgeRequest Request(params string[] sources) =>
        new() { SellerId = Seller, SourceEventIds = sources, RetentionYears = Years, AsOf = Today };

    private static async Task<T> InTransactionAsync<T>(TaxDocumentDb db, Func<NpgsqlTransaction, Task<T>> work)
    {
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var result = await work(transaction);
        await transaction.CommitAsync();
        return result;
    }

    private static Task<(RetentionPurgePlan Plan, int Deleted)> PurgeAsync(TaxDocumentDb db, RetentionPurgeRequest request) =>
        InTransactionAsync(db, async tx =>
        {
            var plan = await TaxDocumentRetentionPurge.CountAsync(tx, TaxDocumentDb.Map(), request);
            return (plan, await TaxDocumentRetentionPurge.PurgeAsync(tx, TaxDocumentDb.Map(), request, plan.RowIds));
        });

    private static Task<long> RowsAsync(TaxDocumentDb db) => db.ScalarAsync<long>("SELECT count(*) FROM tax_documents");

    private static Task<long> AuditAsync(TaxDocumentDb db) => db.ScalarAsync<long>("SELECT count(*) FROM themia_etax_retention_purges");

    private static string Setting(DateOnly cutoff) => $"SET LOCAL themia.etax.retention_purge_before = '{cutoff:yyyy-MM-dd}';";

    [Fact]
    public async Task Purge_ShouldDeleteAndAudit_ASentDocumentOlderThanTheCutoff()
    {
        var db = await PurgeDbAsync();
        var id = await InsertAsync(db, "a", Cutoff.AddDays(-1));
        await InsertAsync(db, "b", Cutoff);

        var (plan, deleted) = await PurgeAsync(db, Request("a", "b"));

        Assert.Equal(1, deleted);
        Assert.Equal([id], plan.RowIds);
        Assert.Equal(new RetentionPurgeSkip("b", RetentionPurgeSkipReason.TooRecent), Assert.Single(plan.Skipped));
        Assert.Equal(1L, await RowsAsync(db));
        Assert.Equal(id.ToString(), await db.ScalarAsync<string>("SELECT row_id FROM themia_etax_retention_purges"));
    }

    [Theory]
    [InlineData(TaxDocumentDb.Issued)]
    [InlineData(2)]
    [InlineData(TaxDocumentDb.Failed)]
    public async Task Purge_ShouldKeep_ADocumentThatWasNeverSent(int state)
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Old, state);

        var (plan, deleted) = await PurgeAsync(db, Request("a"));

        Assert.Equal(0, deleted);
        Assert.Equal(RetentionPurgeSkipReason.NotSent, Assert.Single(plan.Skipped).Reason);
        await db.RefusedAsync($"BEGIN; {Setting(Cutoff)} DELETE FROM tax_documents; COMMIT");
    }

    [Fact]
    public async Task Purge_ShouldKeepTheWholeChain_WhileAnyRevisionIsTooRecent_AndRemoveItWholeAfterwards()
    {
        var db = await PurgeDbAsync();
        var young = await InsertAsync(db, "a", Today, revision: 2);
        await InsertAsync(db, "a", Old, TaxDocumentDb.Cancelled, replacedBy: young);
        var replacement = await InsertAsync(db, "b", Old, revision: 2);
        await InsertAsync(db, "b", Old, TaxDocumentDb.Cancelled, replacedBy: replacement);

        var (plan, deleted) = await PurgeAsync(db, Request("a", "b"));

        Assert.Equal(2, deleted);
        Assert.Equal(new RetentionPurgeSkip("a", RetentionPurgeSkipReason.TooRecent), Assert.Single(plan.Skipped));
        Assert.Equal(2L, await RowsAsync(db));
    }

    [Fact]
    public async Task Purge_ShouldSkip_WhatARowOutsideTheRequestPointsAt_AndLegacyRowsWithoutADate()
    {
        var db = await PurgeDbAsync();
        var target = await InsertAsync(db, "a", Old);
        await InsertAsync(db, "other", Old, TaxDocumentDb.Cancelled, replacedBy: target);
        await InsertAsync(db, "undated", issued: null, legacy: true);
        await InsertAsync(db, "legacy", Old, TaxDocumentDb.Issued, legacy: true);

        var (plan, deleted) = await PurgeAsync(db, Request("a", "undated", "legacy"));

        Assert.Equal(1, deleted);
        Assert.Contains(new RetentionPurgeSkip("a", RetentionPurgeSkipReason.LinkedOutside), plan.Skipped);
        Assert.Contains(new RetentionPurgeSkip("undated", RetentionPurgeSkipReason.NoIssueDate), plan.Skipped);
    }

    [Fact]
    public async Task Purge_ShouldTouchOnlyTheSellersRows_AndBeIdempotent()
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Old);
        await InsertAsync(db, "a", Old, seller: "seller-2", revision: 2);

        var first = await PurgeAsync(db, Request("a"));
        var second = await PurgeAsync(db, Request("a"));

        Assert.Equal((1, 0), (first.Deleted, second.Deleted));
        Assert.Equal(1L, await RowsAsync(db));
        Assert.Equal(1L, await AuditAsync(db));
    }

    [Fact]
    public async Task Purge_ShouldThrow_AndLeaveEverything_WhenTheRowsChangedSinceTheCount()
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Old);
        await db.ExecuteAsync("CREATE TABLE evidence (n int); INSERT INTO evidence VALUES (1)");

        await using (var connection = new NpgsqlConnection(db.ConnectionString))
        {
            await connection.OpenAsync();
            await using var tx = await connection.BeginTransactionAsync();
            var plan = await TaxDocumentRetentionPurge.CountAsync(tx, TaxDocumentDb.Map(), Request("a"));
            await using (var change = new NpgsqlCommand(
                $"DELETE FROM evidence; INSERT INTO tax_documents (id, kind, source_event_id, revision, seller_id, issue_date, state) VALUES (gen_random_uuid(), 1, 'a', 2, '{Seller}', current_date, 1)",
                connection, tx))
            {
                await change.ExecuteNonQueryAsync();
            }

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => TaxDocumentRetentionPurge.PurgeAsync(tx, TaxDocumentDb.Map(), Request("a"), plan.RowIds));
        }

        Assert.Equal(1L, await RowsAsync(db));
        Assert.Equal(1L, await db.ScalarAsync<long>("SELECT count(*) FROM evidence"));
        Assert.Equal(0L, await AuditAsync(db));
    }

    [Fact]
    public async Task Count_ShouldLockTheRows_UntilTheTransactionEnds()
    {
        var db = await PurgeDbAsync();
        var id = await InsertAsync(db, "a", Old);

        await InTransactionAsync(db, async tx =>
        {
            await TaxDocumentRetentionPurge.CountAsync(tx, TaxDocumentDb.Map(), Request("a"));
            var blocked = await db.RefusedAsync($"SET lock_timeout = '200ms'; UPDATE tax_documents SET attempts = 1 WHERE id = '{id}'");
            Assert.Equal(PostgresErrorCodes.LockNotAvailable, blocked.SqlState);
            return 0;
        });
    }

    [Fact]
    public async Task Database_ShouldRefuseACutoffInsideTheFloor_EvenWhenSetByHand()
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Today.AddDays(-7));

        var ex = await db.RefusedAsync($"BEGIN; {Setting(Today.AddDays(-1))} DELETE FROM tax_documents; COMMIT");

        Assert.Equal(IntegrityViolation, ex.SqlState);
        Assert.Equal(1L, await RowsAsync(db));
        Assert.Equal(0L, await AuditAsync(db));
    }

    [Fact]
    public async Task Database_ShouldKeepTheFloor_WhenTheCallersSearchPathShadowsABuiltIn()
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Today.AddDays(-7));
        await db.ExecuteAsync(
            "CREATE FUNCTION public.make_interval(years integer) RETURNS interval LANGUAGE sql AS $$ SELECT interval '0' $$");

        var ex = await db.RefusedAsync(
            $"BEGIN; SET LOCAL search_path = public, pg_catalog; {Setting(Today.AddDays(-1))} DELETE FROM tax_documents; COMMIT");

        Assert.Equal(IntegrityViolation, ex.SqlState);
        Assert.Equal(1L, await RowsAsync(db));
    }

    [Fact]
    public async Task OptIn_ShouldPinTheSearchPath_OfEveryGuardFunction()
    {
        var db = await PurgeDbAsync();

        var pinned = await db.ScalarAsync<long>("""
            SELECT count(*) FROM pg_proc p JOIN pg_trigger t ON t.tgfoid = p.oid
             WHERE NOT t.tgisinternal AND p.proconfig = ARRAY['search_path=pg_catalog, pg_temp']
            """);
        var triggers = await db.ScalarAsync<long>("SELECT count(*) FROM pg_trigger WHERE NOT tgisinternal");

        Assert.Equal(4L, triggers);
        Assert.Equal(triggers, pinned);
    }

    [Fact]
    public async Task Database_ShouldAllowTheAppsDay_RunningOneDayAheadOfUtc()
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Cutoff);
        var bangkokTomorrow = (await db.ScalarAsync<DateTime>("SELECT ((current_date + 1) - make_interval(years => 7))::timestamp"));

        await db.ExecuteAsync($"BEGIN; {Setting(DateOnly.FromDateTime(bangkokTomorrow))} DELETE FROM tax_documents WHERE issue_date < DATE '{bangkokTomorrow:yyyy-MM-dd}'; COMMIT");

        Assert.Equal(0L, await RowsAsync(db));
    }

    [Fact]
    public async Task OrdinaryStatements_ShouldStayRefused_AfterAPurgeOnTheSameConnection()
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Old);
        await InsertAsync(db, "b", Old);
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using (var tx = await connection.BeginTransactionAsync())
        {
            var plan = await TaxDocumentRetentionPurge.CountAsync(tx, TaxDocumentDb.Map(), Request("a"));
            await TaxDocumentRetentionPurge.PurgeAsync(tx, TaxDocumentDb.Map(), Request("a"), plan.RowIds);
            await tx.CommitAsync();
        }

        await using var delete = new NpgsqlCommand("DELETE FROM tax_documents", connection);
        var ex = await Assert.ThrowsAsync<PostgresException>(() => delete.ExecuteNonQueryAsync());

        Assert.Equal(IntegrityViolation, ex.SqlState);
        await db.RefusedAsync("TRUNCATE tax_documents");
        await db.RefusedAsync($"BEGIN; {Setting(Cutoff)} UPDATE tax_documents SET document_number = 'x'; COMMIT");
        await db.RefusedAsync("DELETE FROM themia_etax_retention_purges");
        await db.RefusedAsync("UPDATE themia_etax_retention_purges SET row_id = 'x'");
        await db.RefusedAsync("TRUNCATE themia_etax_retention_purges");
    }

    [Fact]
    public async Task WithoutOptIn_ShouldStillRefuseDelete_WithTheSettingOn()
    {
        var db = new TaxDocumentDb(await postgres.CreateDatabaseAsync());
        await db.CreateTableAsync();
        await db.RunAsync(PostgresTaxDocumentGuardSql.Immutability(TaxDocumentDb.Map()));
        await InsertAsync(db, "a", Old);

        await db.RefusedAsync($"BEGIN; {Setting(Cutoff)} DELETE FROM tax_documents; COMMIT");
    }

    [Fact]
    public async Task Audit_ShouldBeWritten_WhenTheCallersSearchPathDoesNotHoldTheSchema_AndReplayingIsSafe()
    {
        var db = new TaxDocumentDb(await postgres.CreateDatabaseAsync());
        await db.ExecuteAsync("CREATE SCHEMA billing");
        await db.CreateTableAsync("billing.tax_documents");
        var map = TaxDocumentDb.Map(schema: "billing");
        await db.RunAsync(PostgresTaxDocumentGuardSql.RetentionPurge(map, Years));
        await db.RunAsync(PostgresTaxDocumentGuardSql.RetentionPurge(map, Years));
        await db.ExecuteAsync("""
            INSERT INTO billing.tax_documents (id, kind, source_event_id, revision, seller_id, issue_date, state)
            VALUES (gen_random_uuid(), 1, 'legacy', 1, 'seller-1', DATE '2000-01-01', 1)
            """);

        await db.ExecuteAsync($"BEGIN; {Setting(Cutoff)} SET LOCAL search_path = pg_catalog; DELETE FROM billing.tax_documents; COMMIT");

        Assert.Equal(1L, await db.ScalarAsync<long>("SELECT count(*) FROM billing.themia_etax_retention_purges"));
    }

    [Theory]
    [InlineData("issue_date")]
    [InlineData("source_event_id")]
    public void OptIn_ShouldRefuseAMap_ThatLeavesAPurgeKeyMutable(string column)
    {
        var map = TaxDocumentDb.Map() with
        {
            ImmutableColumns = [.. TaxDocumentDb.Map().ImmutableColumns.Where(c => c != column)],
        };

        Assert.Throws<ArgumentException>(() => PostgresTaxDocumentGuardSql.RetentionPurge(map, Years));
    }

    [Fact]
    public async Task LegacyIssueDate_ShouldNotBeRewritable_AfterOptIn()
    {
        var db = await PurgeDbAsync();
        await InsertAsync(db, "a", Today, legacy: true);

        await db.RefusedAsync("UPDATE tax_documents SET issue_date = DATE '2000-01-01'");
        await db.RefusedAsync("UPDATE tax_documents SET issue_date = NULL");
    }

    [Fact]
    public async Task Count_ShouldRefuseAShortPeriod_AndAnOversizedBatch()
    {
        var db = await PurgeDbAsync();

        await InTransactionAsync(db, async tx =>
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => TaxDocumentRetentionPurge.CountAsync(tx, TaxDocumentDb.Map(), Request("a") with { RetentionYears = 4 }));
            await Assert.ThrowsAsync<ArgumentException>(() => TaxDocumentRetentionPurge.CountAsync(
                tx, TaxDocumentDb.Map(), Request([.. Enumerable.Range(0, 501).Select(i => $"s{i}")])));
            return 0;
        });
    }
}
