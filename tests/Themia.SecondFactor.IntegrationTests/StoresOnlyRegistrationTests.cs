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
public sealed class StoresOnlyRegistrationTests(PostgresFixture fixture)
{
    private const string UnreachableConnectionString = "Host=127.0.0.1;Port=1;Username=u;Password=p;Database=d;Timeout=1";

    private static ServiceProvider BuildHostServices(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddThemiaSecondFactorPostgresStores(connectionString);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private async Task<string> CreateEmptyDatabaseAsync()
    {
        var name = "sf_" + Guid.NewGuid().ToString("N");
        await fixture.ExecuteAsync($"CREATE DATABASE {name}");
        return new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = name, Pooling = false }.ConnectionString;
    }

    private static async Task<bool> TableExistsAsync(string connectionString, string table)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT to_regclass(@t) IS NOT NULL", connection);
        command.Parameters.AddWithValue("t", table);
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    [Fact]
    public void AddThemiaSecondFactorPostgresStores_ShouldBuildWithValidateOnBuild_WhenNoDatabaseIsReachable()
    {
        using var provider = BuildHostServices(UnreachableConnectionString);

        Assert.NotNull(provider.GetService<IMfaMethodStore>());
    }

    [Fact]
    public async Task AddThemiaSecondFactorPostgresStores_ShouldNotCreateTheSchema_AndHostStartShouldThrow_UntilMigrateHasRun()
    {
        var connectionString = await CreateEmptyDatabaseAsync();
        await using var provider = BuildHostServices(connectionString);

        Assert.False(await TableExistsAsync(connectionString, "second_factor_methods"));
        Assert.False(await TableExistsAsync(connectionString, "version_info"));
        await Assert.ThrowsAsync<SchemaVisibilityException>(() => StartHostedServicesAsync(provider));

        SecondFactorPostgresSchema.Migrate(connectionString);

        await StartHostedServicesAsync(provider);
        Assert.True(await TableExistsAsync(connectionString, "second_factor_methods"));
    }

    [Fact]
    public async Task Migrate_ShouldBeSafeToRunTwice()
    {
        var connectionString = await CreateEmptyDatabaseAsync();

        SecondFactorPostgresSchema.Migrate(connectionString);
        SecondFactorPostgresSchema.Migrate(connectionString);

        Assert.True(await TableExistsAsync(connectionString, "second_factor_audit"));
    }

    [Fact]
    public async Task AddThemiaSecondFactorPostgres_ShouldStillCreateTheSchema_AtRegistration()
    {
        var connectionString = await CreateEmptyDatabaseAsync();

        await using var provider = new ServiceCollection().AddLogging().AddThemiaSecondFactorPostgres(connectionString).BuildServiceProvider();

        Assert.True(await TableExistsAsync(connectionString, "second_factor_methods"));
    }

    [Fact]
    public void AddThemiaSecondFactorPostgres_ShouldRefuseANullCollection_BeforeMigrating() =>
        Assert.Throws<ArgumentNullException>(() => ServiceCollectionExtensions.AddThemiaSecondFactorPostgres(null!, UnreachableConnectionString));

    private static async Task StartHostedServicesAsync(ServiceProvider provider)
    {
        foreach (var service in provider.GetServices<IHostedService>())
        {
            await service.StartAsync(CancellationToken.None);
        }
    }
}
