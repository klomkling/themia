using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Npgsql;

using Themia.Data.Probes;
using Themia.SecondFactor.PostgreSql;

using Xunit;

namespace Themia.SecondFactor.IntegrationTests;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResetFunctionsProbeTests(PostgresFixture fixture)
{
    private const string ResetUser = "second_factor_reset_user(text,text,text,text,text,timestamptz)";
    private const string BreakGlass = "second_factor_break_glass_reset(text,text,text)";
    private const string UnreachableConnectionString = "Host=127.0.0.1;Port=1;Username=u;Password=p;Database=d;Timeout=1";

    private sealed class CapturedLogs : ILoggerProvider
    {
        public List<(string Category, LogLevel Level)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Capture(categoryName, Entries);

        public void Dispose()
        {
        }

        private sealed class Capture(string category, List<(string, LogLevel)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                entries.Add((category, logLevel));
        }
    }

    private async Task<string> MigratedDatabaseAsync()
    {
        var name = "sf_" + Guid.NewGuid().ToString("N");
        await fixture.ExecuteAsync($"CREATE DATABASE {name}");
        var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = name, Pooling = false }.ConnectionString;
        SecondFactorPostgresSchema.Migrate(connectionString);
        return connectionString;
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static ServiceProvider StoresProvider(string connectionString, CapturedLogs? logs = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            if (logs is not null)
            {
                builder.AddProvider(logs);
            }
        });
        services.AddThemiaSecondFactorPostgresStores(connectionString);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static async Task StartAsync(ServiceProvider provider)
    {
        foreach (var service in provider.GetServices<IHostedService>())
        {
            await service.StartAsync(CancellationToken.None);
        }
    }

    private static async Task<SchemaVisibilityException> StartExpectingRefusalAsync(string connectionString)
    {
        await using var provider = StoresProvider(connectionString);
        return await Assert.ThrowsAsync<SchemaVisibilityException>(() => StartAsync(provider));
    }

    [Fact]
    public async Task Start_ShouldPass_WhenBothFunctionsExistAndArePinned()
    {
        var connectionString = await MigratedDatabaseAsync();
        await using var provider = StoresProvider(connectionString);

        await StartAsync(provider);
    }

    [Theory]
    [InlineData(ResetUser, "second_factor_reset_user")]
    [InlineData(BreakGlass, "second_factor_break_glass_reset")]
    public async Task Start_ShouldRefuse_WhenAResetFunctionIsMissing(string signature, string name)
    {
        var connectionString = await MigratedDatabaseAsync();
        await ExecuteAsync(connectionString, $"DROP FUNCTION {signature}");

        var error = await StartExpectingRefusalAsync(connectionString);

        Assert.Contains(name, error.Message);
        Assert.Contains("restore", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(ResetUser)]
    [InlineData(BreakGlass)]
    public async Task Start_ShouldRefuse_WhenSearchPathIsCleared_AndTheMessageRepairStatementFixesIt(string signature)
    {
        var connectionString = await MigratedDatabaseAsync();
        await ExecuteAsync(connectionString, $"ALTER FUNCTION {signature} RESET search_path");

        var error = await StartExpectingRefusalAsync(connectionString);

        Assert.Contains($"ALTER FUNCTION public.{signature} SET search_path = pg_catalog, public, pg_temp", error.Message);

        SecondFactorPostgresSchema.Migrate(connectionString);
        await StartExpectingRefusalAsync(connectionString);

        await ExecuteAsync(connectionString, $"ALTER FUNCTION public.{signature} SET search_path = pg_catalog, public, pg_temp");
        await using var repaired = StoresProvider(connectionString);
        await StartAsync(repaired);
    }

    [Fact]
    public async Task Start_ShouldRefuse_WhenSearchPathWasCapturedFromTheSession()
    {
        var connectionString = await MigratedDatabaseAsync();
        await ExecuteAsync(connectionString, $"ALTER FUNCTION {ResetUser} RESET search_path; ALTER FUNCTION {ResetUser} SET search_path FROM CURRENT");

        await StartExpectingRefusalAsync(connectionString);
    }

    [Fact]
    public async Task Start_ShouldRefuse_WhenSearchPathHasAnExtraEntry()
    {
        var connectionString = await MigratedDatabaseAsync();
        await ExecuteAsync(connectionString, $"ALTER FUNCTION {BreakGlass} SET search_path = pg_catalog, public, pg_temp, other");

        await StartExpectingRefusalAsync(connectionString);
    }

    [Fact]
    public async Task Start_ShouldRefuse_WhenTheDefaultOverloadMeetsADriftedFunction()
    {
        var connectionString = await MigratedDatabaseAsync();
        await using var healthy = new ServiceCollection().AddLogging().AddThemiaSecondFactorPostgres(connectionString).BuildServiceProvider();
        await StartAsync(healthy);
        await ExecuteAsync(connectionString, $"ALTER FUNCTION {ResetUser} RESET search_path");

        await using var provider = new ServiceCollection().AddLogging().AddThemiaSecondFactorPostgres(connectionString).BuildServiceProvider();

        await Assert.ThrowsAsync<SchemaVisibilityException>(() => StartAsync(provider));
    }

    private async Task<string> MixedCaseSchemaDatabaseAsync()
    {
        var connectionString = await MigratedDatabaseAsync();
        const string schema = "My-App";
        await ExecuteAsync(connectionString, $"CREATE SCHEMA \"{schema}\"");
        await ExecuteAsync(connectionString, $"ALTER TABLE second_factor_audit SET SCHEMA \"{schema}\"");
        foreach (var signature in new[] { ResetUser, BreakGlass })
        {
            await ExecuteAsync(connectionString, $"ALTER FUNCTION {signature} SET SCHEMA \"{schema}\"");
            await ExecuteAsync(connectionString, $"ALTER FUNCTION \"{schema}\".{signature} SET search_path = pg_catalog, \"{schema}\", pg_temp");
        }

        await ExecuteAsync(connectionString, "CREATE FUNCTION public.second_factor_break_glass_reset(a text, b text, c text) RETURNS void LANGUAGE sql AS 'SELECT 1'");
        await ExecuteAsync(connectionString, "CREATE FUNCTION public.second_factor_reset_user(a text, b text, c text, d text, e text, f timestamptz) RETURNS void LANGUAGE sql AS 'SELECT 1'");
        return connectionString;
    }

    [Fact]
    public async Task Start_ShouldPass_WhenTheFunctionsAreInAMixedCaseSchemaAndADecoyExistsInPublic()
    {
        var connectionString = await MixedCaseSchemaDatabaseAsync();
        var schemaFirst = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = "\"My-App\",public" }.ConnectionString;
        await using var provider = StoresProvider(schemaFirst);

        await StartAsync(provider);
    }

    [Fact]
    public async Task Start_ShouldRefuse_WhenTheConnectionResolvesADecoyCopyBeforeTheRealFunction()
    {
        var connectionString = await MixedCaseSchemaDatabaseAsync();
        var decoyFirst = new NpgsqlConnectionStringBuilder(connectionString) { SearchPath = "public,\"My-App\"" }.ConnectionString;
        await using var provider = StoresProvider(decoyFirst);

        await Assert.ThrowsAsync<SchemaVisibilityException>(() => StartAsync(provider));
    }

    [Fact]
    public async Task Start_ShouldStayQuietAboutFunctions_WhenTheTablesAreMissing_AndTheTableProbeAlonePointsAtThem()
    {
        var name = "sf_" + Guid.NewGuid().ToString("N");
        await fixture.ExecuteAsync($"CREATE DATABASE {name}");
        var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = name, Pooling = false }.ConnectionString;
        await using var provider = StoresProvider(connectionString);
        var thrown = new List<Exception>();

        foreach (var service in provider.GetServices<IHostedService>())
        {
            try
            {
                await service.StartAsync(CancellationToken.None);
            }
            catch (SchemaVisibilityException ex)
            {
                thrown.Add(ex);
            }
        }

        Assert.Single(thrown);
        Assert.Contains("second_factor_", thrown[0].Message);
    }

    [Fact]
    public async Task Start_ShouldWarnFromTheFunctionProbeAndNotThrow_WhenTheDatabaseIsUnreachable()
    {
        var logs = new CapturedLogs();
        await using var provider = StoresProvider(UnreachableConnectionString, logs);

        await StartAsync(provider);

        Assert.Contains(logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Category.EndsWith("ResetFunctionsProbe", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Start_ShouldPropagateCancellation_NotLogItAsAnUnverifiedProbe()
    {
        var connectionString = await MigratedDatabaseAsync();
        var logs = new CapturedLogs();
        await using var provider = StoresProvider(connectionString, logs);
        var probe = provider.GetServices<IHostedService>().Single(service => service.GetType().Name == "ResetFunctionsProbe");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => probe.StartAsync(cancelled.Token));
        Assert.DoesNotContain(logs.Entries, entry => entry.Category.EndsWith("ResetFunctionsProbe", StringComparison.Ordinal) && entry.Level == LogLevel.Warning);
    }
}
