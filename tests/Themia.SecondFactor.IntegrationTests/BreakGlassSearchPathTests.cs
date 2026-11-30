using Dapper;

using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Themia.SecondFactor.PostgreSql;

using Xunit;

namespace Themia.SecondFactor.IntegrationTests;

/// <summary>
/// coord #0253: the reset functions must resolve their tables from the schema they were migrated into, whatever the
/// caller's temp schema or role-named schema holds. Each shadow test would send the audit row or the wipe to the caller's own table.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class BreakGlassSearchPathTests(PostgresFixture fixture)
{
    private const string AuditColumns =
        "(at timestamptz, tenant_id text, target_user_id text, actor text, action text, method_kind text, reason text)";

    private const string BreakGlassCall = "SELECT second_factor_break_glass_reset(NULL, @user, 'ticket 1')";

    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static readonly string[] ResetFunctions = ["second_factor_reset_user", "second_factor_break_glass_reset"];

    private static string NewUser() => Guid.NewGuid().ToString("D");

    private async Task SeedMethodAsync(string user) =>
        Assert.Equal(MfaEnrolOutcome.Added, await fixture.Get<IMfaMethodStore>().AddAsync(new NewMfaMethod
        {
            TenantId = null, UserId = user, Kind = MfaMethodKind.Totp, Label = "Authenticator",
            SecretProtected = "cipher", ProtectionScheme = "test-v1", EnrolledAt = Now,
        }));

    private async Task<long> CountAsync(string sql, object args)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        return await connection.ExecuteScalarAsync<long>(sql, args);
    }

    private async Task<NpgsqlConnection> OpenAsOperatorAsync(string role)
    {
        await fixture.ExecuteAsync($"CREATE ROLE {role}; " + string.Format(ResetStoreTests.RunbookGrants, role));
        var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync($"SET ROLE {role}");
        return connection;
    }

    [Fact]
    public async Task BreakGlass_ShouldAuditTheRealTable_WhenTheCallerHasATempTableOfTheSameName()
    {
        var user = NewUser();
        await SeedMethodAsync(user);
        await using var connection = await OpenAsOperatorAsync("sf_tmpa_" + Guid.NewGuid().ToString("N")[..8]);
        await connection.ExecuteAsync($"CREATE TEMP TABLE second_factor_audit {AuditColumns}");

        await connection.ExecuteScalarAsync<int>(BreakGlassCall, new { user });

        Assert.Equal(1, await CountAsync("SELECT count(*) FROM second_factor_audit WHERE target_user_id = @user", new { user }));
        Assert.Equal(0, await connection.ExecuteScalarAsync<long>("SELECT count(*) FROM pg_temp.second_factor_audit"));
    }

    [Fact]
    public async Task BreakGlass_ShouldWipeTheRealMethods_WhenTheCallerHasATempTableOfTheSameName()
    {
        var user = NewUser();
        await SeedMethodAsync(user);
        await using var connection = await OpenAsOperatorAsync("sf_tmpm_" + Guid.NewGuid().ToString("N")[..8]);
        await connection.ExecuteAsync("CREATE TEMP TABLE second_factor_methods (user_id text, tenant_id text)");
        await connection.ExecuteAsync("INSERT INTO pg_temp.second_factor_methods VALUES (@user, NULL)", new { user });

        await connection.ExecuteScalarAsync<int>(BreakGlassCall, new { user });

        Assert.Equal(0, await CountAsync("SELECT count(*) FROM second_factor_methods WHERE user_id = @user", new { user }));
        Assert.Equal(1, await connection.ExecuteScalarAsync<long>("SELECT count(*) FROM pg_temp.second_factor_methods"));
    }

    [Fact]
    public async Task BreakGlass_ShouldAuditTheRealTable_WhenTheOperatorOwnsASchemaNamedAfterItself()
    {
        var user = NewUser();
        await SeedMethodAsync(user);
        var role = "sf_usr_" + Guid.NewGuid().ToString("N")[..8];
        await using var connection = await OpenAsOperatorAsync(role);
        await fixture.ExecuteAsync(
            $"CREATE SCHEMA {role} AUTHORIZATION {role}; CREATE TABLE {role}.second_factor_audit {AuditColumns}; " +
            $"ALTER TABLE {role}.second_factor_audit OWNER TO {role}");

        await connection.ExecuteScalarAsync<int>(BreakGlassCall, new { user });

        Assert.Equal(1, await CountAsync("SELECT count(*) FROM public.second_factor_audit WHERE target_user_id = @user", new { user }));
        Assert.Equal(0, await CountAsync($"SELECT count(*) FROM {role}.second_factor_audit", new { }));
    }

    [Fact]
    public async Task ResetFunctions_ShouldPinPgCatalogFirstAndPgTempLast_WithNoUserSchema()
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        var rows = (await connection.QueryAsync<(string Name, string[] Config)>(
            "SELECT proname, proconfig FROM pg_proc WHERE proname = ANY(@names)", new { names = ResetFunctions })).ToList();

        Assert.Equal(ResetFunctions.Order(), rows.Select(r => r.Name).Order());
        foreach (var (_, config) in rows)
        {
            var path = Assert.Single(config, c => c.StartsWith("search_path=", StringComparison.Ordinal));
            Assert.StartsWith("search_path=pg_catalog, ", path, StringComparison.Ordinal);
            Assert.EndsWith(", pg_temp", path, StringComparison.Ordinal);
            Assert.DoesNotContain("$user", path, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ResetFunctions_ShouldLiveInTheMigratedSchema_WhenItIsNotPublic()
    {
        var database = "sf_app_" + Guid.NewGuid().ToString("N")[..8];
        await fixture.ExecuteAsync($"CREATE DATABASE {database}");
        var appConnection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = database };
        await using (var admin = new NpgsqlConnection(appConnection.ConnectionString))
        {
            await admin.ExecuteAsync("CREATE SCHEMA sf_app");
        }

        appConnection.SearchPath = "sf_app";
        await using var services = new ServiceCollection().AddThemiaSecondFactorPostgres(appConnection.ConnectionString).BuildServiceProvider();

        await using var connection = new NpgsqlConnection(appConnection.ConnectionString);
        var rows = (await connection.QueryAsync<(string Schema, string[] Config)>(
            "SELECT n.nspname, p.proconfig FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE p.proname = ANY(@names)",
            new { names = ResetFunctions })).ToList();

        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal("sf_app", r.Schema));
        Assert.All(rows, r => Assert.Contains("search_path=pg_catalog, sf_app, pg_temp", r.Config));
    }
}
