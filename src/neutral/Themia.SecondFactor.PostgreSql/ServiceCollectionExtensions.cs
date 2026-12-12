using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Npgsql;

using Themia.Data.Migrations;
using Themia.Data.Migrations.PostgreSql;
using Themia.Data.Probes;
using Themia.SecondFactor.PostgreSql.Migrations;

namespace Themia.SecondFactor.PostgreSql;

/// <summary>DI entry point for the PostgreSQL-backed <c>Themia.SecondFactor</c> stores (PostgreSQL 15+).</summary>
public static class ServiceCollectionExtensions
{
    private static readonly string[] Tables =
    [
        "second_factor_methods",
        "second_factor_recovery_codes",
        "second_factor_user_state",
        "second_factor_webauthn_ceremonies",
        "second_factor_audit",
    ];

    /// <summary>
    /// Registers the method, recovery-code, user-state, ceremony and audit stores and runs the schema migration
    /// immediately so the tables exist. It opens a database connection while the container is being built; a host that
    /// must build without a reachable database, or that migrates from a separate step, uses
    /// <see cref="AddThemiaSecondFactorPostgresStores"/> and <see cref="SecondFactorPostgresSchema.Migrate"/> instead.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="connectionString">PostgreSQL connection string.</param>
    public static IServiceCollection AddThemiaSecondFactorPostgres(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        SecondFactorPostgresSchema.Migrate(connectionString);
        return services.AddThemiaSecondFactorPostgresStores(connectionString);
    }

    /// <summary>
    /// Registers the same stores, ceremony purge and schema probe as <see cref="AddThemiaSecondFactorPostgres"/> but does not touch
    /// the database: no connection is opened while the container is built, so it works without a reachable database (including
    /// <c>ValidateOnBuild</c>).
    /// </summary>
    /// <remarks>
    /// The caller owns the schema. Run <see cref="SecondFactorPostgresSchema.Migrate"/> to completion <b>before the host starts</b>
    /// and on <b>every boot or deploy</b>, not once: the schema probe checks the five tables only, so a database that has just the
    /// first migration passes it and then fails on the first admin reset (the reset function is added by a later migration), and a
    /// database missing only the later hardening migration fails nothing and is silently less protected.
    /// <para>
    /// At host start the probe throws <see cref="Themia.Data.Probes.SchemaVisibilityException"/> when a table does not resolve; it does
    /// not wait or retry, so migrating from a hosted service registered later, or after the host is running, kills the host on a fresh
    /// database. An unreachable database at start only logs a warning and the host still starts, by design.
    /// </para>
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="connectionString">PostgreSQL connection string.</param>
    public static IServiceCollection AddThemiaSecondFactorPostgresStores(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        MigrationEngineRegistry.Add(PostgresMigrationEngine.Adapter);

        services.TryAddSingleton(new SecondFactorDataSource(connectionString));
        services.TryAddSingleton<IMfaMethodStore, PostgresMfaMethodStore>();
        services.TryAddSingleton<IMfaRecoveryCodeStore, PostgresMfaRecoveryCodeStore>();
        services.TryAddSingleton<IMfaUserStateStore, PostgresMfaUserStateStore>();
        services.TryAddSingleton<IMfaCeremonyStore, PostgresMfaCeremonyStore>();
        services.TryAddSingleton<IMfaAuditLog, PostgresMfaAuditLog>();
        services.TryAddSingleton<IMfaResetStore, PostgresMfaResetStore>();
        services.AddHostedService<CeremonyPurgeService>();

        services.AddPostgresSchemaProbe(
            "Themia.SecondFactor",
            _ =>
            {
                var connection = new NpgsqlConnection(connectionString);
                connection.Open();
                return connection;
            },
            Tables);

        return services;
    }
}
