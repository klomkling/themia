using System.Data.Common;
using Dapper;
using FluentMigrator.Runner;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using Npgsql;
using Themia.Content.Migrations;
using Themia.Data.Migrations;
using Xunit;

namespace Themia.Content.IntegrationTests;

public abstract class ContentCategoryUpgradeTests(ContentEngineFixture fixture)
{
    private const long SchemaVersion = 202609140001;
    private static readonly System.Reflection.Assembly MigrationAssembly = typeof(ContentSchemaMigration).Assembly;

    /// <summary>Creates an empty database and returns its connection string.</summary>
    protected abstract Task<string> CreateFreshDatabaseAsync();

    /// <summary>A connection of this engine to the given database.</summary>
    protected abstract DbConnection Connect(string connectionString);

    protected async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = Connect(connectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql);
    }

    private void Migrate(string connectionString, Action<IMigrationRunner> action)
    {
        using var provider = new ServiceCollection()
            .AddFluentMigratorCore()
            .ConfigureRunner(rb =>
            {
                fixture.MigrationAdapter.ConfigureRunner(rb);
                rb.WithGlobalConnectionString(connectionString).ScanIn(MigrationAssembly).For.Migrations();
            })
            .AddSingleton<IVersionTableMetaData>(new ThemiaVersionTable(MigrationAssembly))
            .BuildServiceProvider(false);
        using var scope = provider.CreateScope();
        action(scope.ServiceProvider.GetRequiredService<IMigrationRunner>());
    }

    [Fact]
    public async Task Migration_ShouldUpgradeExistingRows_RunTwice_AndGoDown()
    {
        var connectionString = await CreateFreshDatabaseAsync();
        Migrate(connectionString, r => r.MigrateUp(SchemaVersion));
        await ExecuteAsync(connectionString,
            "INSERT INTO content_pages (slug, language, title, markdown, current_version, is_published, created_at, updated_at) " +
            "VALUES ('old', 'th', 'Old', 'Body', 1, '1', '2026-09-14 00:00:00', '2026-09-14 00:00:00');");
        await ExecuteAsync(connectionString,
            "INSERT INTO content_page_revisions (page_id, version, title, markdown, created_at) " +
            "SELECT id, 1, title, markdown, created_at FROM content_pages WHERE slug = 'old';");

        ThemiaMigrations.Run(fixture.MigrationAdapter, connectionString, MigrationAssembly);
        ThemiaMigrations.Run(fixture.MigrationAdapter, connectionString, MigrationAssembly);

        await using (var connection = Connect(connectionString))
        {
            await connection.OpenAsync();
            var matching = await connection.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM content_pages WHERE slug = 'old' AND category IS NULL AND summary IS NULL AND sort_order = 0 AND effective_date IS NULL;");
            Assert.Equal(1, matching);
            Assert.Equal(1, await connection.ExecuteScalarAsync<long>(
                "SELECT COUNT(*) FROM content_page_revisions WHERE effective_date IS NULL;"));
        }

        Migrate(connectionString, r => r.MigrateDown(SchemaVersion));

        await Assert.ThrowsAnyAsync<DbException>(() => ExecuteAsync(connectionString, "SELECT sort_order FROM content_pages;"));
        await Assert.ThrowsAnyAsync<DbException>(
            () => ExecuteAsync(connectionString, "SELECT effective_date FROM content_page_revisions;"));
    }
}

[Collection(PostgresContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresContentCategoryUpgradeTests(PostgresContentFixture fixture) : ContentCategoryUpgradeTests(fixture)
{
    protected override DbConnection Connect(string connectionString) => new NpgsqlConnection(connectionString);

    protected override async Task<string> CreateFreshDatabaseAsync()
    {
        var name = "fresh_" + Guid.NewGuid().ToString("N");
        await ExecuteAsync(fixture.ConnectionString, $"CREATE DATABASE {name};");
        return new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = name, Pooling = false }.ConnectionString;
    }
}

[Collection(MySqlContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MySqlContentCategoryUpgradeTests(MySqlContentFixture fixture) : ContentCategoryUpgradeTests(fixture)
{
    protected override DbConnection Connect(string connectionString) => new MySqlConnection(connectionString);

    protected override async Task<string> CreateFreshDatabaseAsync()
    {
        var name = "fresh_" + Guid.NewGuid().ToString("N");
        var root = new MySqlConnectionStringBuilder(fixture.ConnectionString) { UserID = "root", Pooling = false };
        await ExecuteAsync(root.ConnectionString, $"CREATE DATABASE {name};");
        root.Database = name;
        return root.ConnectionString;
    }
}

[Collection(SqlServerContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SqlServerContentCategoryUpgradeTests(SqlServerContentFixture fixture) : ContentCategoryUpgradeTests(fixture)
{
    protected override DbConnection Connect(string connectionString) => new SqlConnection(connectionString);

    protected override async Task<string> CreateFreshDatabaseAsync()
    {
        var name = "fresh_" + Guid.NewGuid().ToString("N");
        await ExecuteAsync(fixture.ConnectionString, $"CREATE DATABASE {name};");
        return new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = name, Pooling = false }.ConnectionString;
    }
}
