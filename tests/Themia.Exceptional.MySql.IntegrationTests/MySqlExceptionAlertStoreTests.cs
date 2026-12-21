using Themia.Exceptional.Alerts;
using Themia.Data.Migrations;
using Themia.Exceptional.Conformance;
using Themia.Exceptional.Migrations;

using Xunit;

namespace Themia.Exceptional.MySql.IntegrationTests;

[Collection(MySqlExceptionalCollection.Name)]
[Trait("Category", "Integration")]
public class MySqlExceptionAlertStoreTests(MySqlExceptionalFixture fixture) : ExceptionAlertStoreConformanceTests
{
    protected MySqlExceptionalFixture Fixture => fixture;

    protected override IExceptionAlertSqlDialect AlertDialect => new MySqlExceptionalDialect(fixture.ConnectionString);

    protected override IExceptionStore ExceptionStore =>
        new ExceptionStoreEngine(new MySqlExceptionalDialect(fixture.ConnectionString), new ExceptionalOptions { ApplicationName = "App" });

    protected override string Quote(string name) => $"`{name}`";

    protected override string VersionTableName =>
        new ThemiaVersionTable(typeof(ExceptionLogMigration).Assembly).TableName;

    protected override void RunMigrations() => ThemiaMigrations.Run(
        MigrationEngine.MySql, fixture.ConnectionString, typeof(ExceptionLogMigration).Assembly);

    protected override string DropUniqueIndexSql => "DROP INDEX `IX_ExceptionAlertState_Exception_Trigger` ON `ExceptionAlertState`";

    private async Task Exec(string sql, params (string Name, object Value)[] ps)
    {
        await using var con = AlertDialect.CreateConnection(); await con.OpenAsync();
        await using var cmd = con.CreateCommand(); cmd.CommandText = sql;
        foreach (var (n, v) in ps) { var p = cmd.CreateParameter(); p.ParameterName = n; p.Value = v; cmd.Parameters.Add(p); }
        await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task FailExhaustedPlan_UsesTheStateIndex_InsteadOfScanningTheTable()
    {
        await InitializeAsync();
        await SeedStateRowsAsync(3000, 1_000_000);
        await Exec("ANALYZE TABLE `ExceptionAlertState`");
        var sql = AlertDialect.FailExhaustedSql
            .Replace("@LeaseSeconds", "300").Replace("@MaxAttempts", "5").Replace("@ApplicationName", "'App'").TrimEnd(';');

        await using var con = AlertDialect.CreateConnection(); await con.OpenAsync();
        await using var cmd = con.CreateCommand(); cmd.CommandText = "EXPLAIN " + sql;
        await using var reader = await cmd.ExecuteReaderAsync(); await reader.ReadAsync();
        var key = reader.GetOrdinal("key");

        Assert.Equal("IX_ExceptionAlertState_App_Status_Claimed", reader.IsDBNull(key) ? null : reader.GetString(key));
    }

    [Fact]
    public async Task StateWrites_RunAtReadCommitted_SoScansTakeNoGapLocks()
    {
        await InitializeAsync();
        await Exec("CREATE TABLE IF NOT EXISTS `IsolationProbe` (`Level` VARCHAR(40) NOT NULL)");
        await Exec("DELETE FROM `IsolationProbe`");
        var store = new DapperExceptionAlertStore(new IsolationProbeDialect(AlertDialect));

        await store.FailExhaustedAsync("App", TimeSpan.FromSeconds(300), 5, default);
        await store.CleanupAsync("App", TimeSpan.FromSeconds(60), default);
        await store.MarkSentAsync(Guid.NewGuid(), default);
        await store.MarkFailedAsync(Guid.NewGuid(), default);
        await store.TryReclaimAsync("App", Guid.NewGuid(), Guid.NewGuid(), TimeSpan.FromSeconds(300), default);

        await using var con = AlertDialect.CreateConnection(); await con.OpenAsync();
        await using var cmd = con.CreateCommand(); cmd.CommandText = "SELECT `Level` FROM `IsolationProbe`";
        var levels = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) levels.Add(reader.GetString(0));

        Assert.Equal(Enumerable.Repeat("READ-COMMITTED", 5), levels);
    }

    /// <summary>Replaces each write statement with one that records the isolation level it ran under.</summary>
    private sealed class IsolationProbeDialect(IExceptionAlertSqlDialect inner) : IExceptionAlertSqlDialect
    {
        private const string Probe = "INSERT INTO `IsolationProbe` (`Level`) SELECT @@transaction_isolation;";

        public System.Data.Common.DbConnection CreateConnection() => inner.CreateConnection();
        public bool IsDuplicateClaim(Exception exception) => inner.IsDuplicateClaim(exception);
        public bool IsDeadlock(Exception exception) => inner.IsDeadlock(exception);
        public string CandidatesSql => inner.CandidatesSql;
        public string ClaimSql => Probe;
        public string ClaimedRowsSql => inner.ClaimedRowsSql;
        public string StaleBatchSql => inner.StaleBatchSql;
        public string ReclaimSql => Probe;
        public string FailExhaustedSql => Probe;
        public string MarkSentSql => Probe;
        public string MarkFailedSql => Probe;
        public string SentBatchesLastHourSql => inner.SentBatchesLastHourSql;
        public string CleanupSql => Probe;
    }

    private async Task SeedStateRowsAsync(int count, int firstId)
    {
        var sb = new System.Text.StringBuilder(
            "INSERT INTO `ExceptionAlertState` (`ExceptionId`,`AlertTrigger`,`Status`,`BatchId`,`ApplicationName`,`ErrorHash`,`Attempts`,`ClaimedAt`) VALUES ");
        for (var i = 0; i < count; i++)
        {
            var stale = i % 3 == 0;
            sb.Append(i == 0 ? "" : ",").Append($"({firstId - i},0,{(i % 5 == 0 ? 2 : 1)},'{Guid.NewGuid()}','App','h',{(stale ? 9 : 1)},")
              .Append(stale ? "TIMESTAMPADD(HOUR,-5,UTC_TIMESTAMP(6)))" : "UTC_TIMESTAMP(6))");
        }
        await Exec(sb.ToString());
    }

    [Fact]
    public void Migrations_CanBeReplayedOverAnAlreadyMigratedDatabase()
    {
        var ex = Record.Exception(() => ThemiaMigrations.Run(
            MigrationEngine.MySql, fixture.ConnectionString, typeof(ExceptionLogMigration).Assembly));

        Assert.Null(ex);
    }
}

/// <summary>
/// The same contract with the server's session time zone away from UTC: lease, cap and sent-at must use the UTC
/// clock, so a +07:00 session must not shift them.
/// </summary>
[Collection(MySqlExceptionalCollection.Name)]
[Trait("Category", "Integration")]
public class MySqlExceptionAlertStoreNonUtcSessionTests(MySqlExceptionalFixture fixture) : MySqlExceptionAlertStoreTests(fixture)
{
    public override async Task InitializeAsync()
    {
        await Fixture.SetGlobalTimeZoneAsync("+07:00");
        await base.InitializeAsync();
    }

    public override async Task DisposeAsync()
    {
        await Fixture.SetGlobalTimeZoneAsync("+00:00");
        await base.DisposeAsync();
    }
}
