using Themia.Data.Migrations;
using Themia.Data.Migrations.PostgreSql;
using Themia.SecondFactor.PostgreSql.Migrations;

namespace Themia.SecondFactor.PostgreSql;

/// <summary>Applies the <c>Themia.SecondFactor</c> PostgreSQL schema on the caller's schedule.</summary>
public static class SecondFactorPostgresSchema
{
    /// <summary>
    /// Applies every pending second-factor migration, serialized behind the migration advisory lock so several instances can call it
    /// at once. Run it to completion before the host starts and on every boot or deploy when the stores were registered with
    /// <see cref="ServiceCollectionExtensions.AddThemiaSecondFactorPostgresStores"/>.
    /// </summary>
    /// <remarks>
    /// It skips migrations the ledger already lists, so it does not repair an admin-reset function that was replaced or altered by hand
    /// afterwards; host start refuses that state and the exception message prints the <c>ALTER FUNCTION</c> that repairs it.
    /// </remarks>
    /// <param name="connectionString">PostgreSQL connection string with rights to create the tables and functions.</param>
    /// <param name="options">Lock wait and logger; pass one to see a contended wait in the boot log. <see langword="null"/> for defaults.</param>
    public static void Migrate(string connectionString, ThemiaMigrationOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        ThemiaMigrations.Run(PostgresMigrationEngine.Adapter, connectionString, options, [typeof(SecondFactorSchemaMigration).Assembly]);
    }
}
