using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Npgsql;

using Themia.Data.Probes;

namespace Themia.SecondFactor.PostgreSql;

/// <summary>
/// Refuses host start when either admin-reset function is missing from the schema that holds <c>second_factor_audit</c>, or runs
/// without <c>search_path = pg_catalog, &lt;schema&gt;, pg_temp</c>. The table probe cannot see either state: a database that has
/// only the first migration, or only the reset-function migration without the hardening one, passes it. A connection or query fault
/// only logs a warning and the host still starts (same semantics as the table probe); only a probe that ran and read a wrong state
/// throws. It does not check function bodies, <c>SECURITY DEFINER</c> or grants, and it runs only at host start. A decoy in an earlier schema
/// with the same arguments plus a defaulted one could still win a call that <c>to_regprocedure</c> does not see; it needs CREATE on a schema
/// earlier on the application's search_path. A database that drops packets delays start by one more connect timeout than the table probe alone.
/// </summary>
internal sealed class ResetFunctionsProbe(SecondFactorDataSource dataSource, ILogger<ResetFunctionsProbe> logger) : IHostedService
{
    private const string Component = "Themia.SecondFactor";

    private const string Query = """
        WITH s AS (
          SELECT n.nspname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
          WHERE c.oid = to_regclass('second_factor_audit'))
        SELECT f.sig, s.nspname, quote_ident(s.nspname), p.oid IS NOT NULL AS present,
               coalesce(format('search_path=pg_catalog, %I, pg_temp', s.nspname) = ANY(p.proconfig), false) AS pinned,
               coalesce(to_regprocedure(f.sig) = p.oid, false) AS reachable
        FROM s CROSS JOIN (VALUES
          ('second_factor_reset_user(text,text,text,text,text,timestamptz)'),
          ('second_factor_break_glass_reset(text,text,text)')) f(sig)
        LEFT JOIN pg_proc p ON p.oid = to_regprocedure(format('%I.%s', s.nspname, f.sig))
        """;

    private sealed record FunctionState(string Signature, string Schema, string QuotedSchema, bool Present, bool Pinned, bool Reachable);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        List<FunctionState> states;
        try
        {
            states = await ReadAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                ex,
                "{Component}: could not check the admin-reset functions, so their presence and search_path pin were not verified. "
                + "This is not evidence of a schema problem.",
                Component);
            return;
        }

        foreach (var state in states)
        {
            if (!state.Present)
            {
                throw new SchemaVisibilityException(
                    $"{Component}: function {state.Signature} does not exist in schema '{state.Schema}' (the schema of second_factor_audit), "
                    + "or exists there with another signature, so the admin reset cannot run. It was dropped or moved after migration: "
                    + $"restore it in schema '{state.Schema}'. If the reset migration has not been applied yet, run SecondFactorPostgresSchema.Migrate. "
                    + "A function re-created by hand is executable by PUBLIC: also run REVOKE ALL ON FUNCTION on it FROM PUBLIC, then grant EXECUTE as docs/second-factor-admin-reset-runbook.md describes (second_factor_reset_user to the application role and the operator role; second_factor_break_glass_reset to the operator role only).");
            }

            if (!state.Pinned)
            {
                throw new SchemaVisibilityException(
                    $"{Component}: function {state.QuotedSchema}.{state.Signature} does not run with search_path = pg_catalog, {state.QuotedSchema}, pg_temp, "
                    + "so a schema earlier on a caller's search_path can shadow what it calls. SecondFactorPostgresSchema.Migrate does not repair this "
                    + "when migration 202611300001 is already recorded; run as the function owner: "
                    + $"ALTER FUNCTION {state.QuotedSchema}.{state.Signature} SET search_path = pg_catalog, {state.QuotedSchema}, pg_temp");
            }

            if (!state.Reachable)
            {
                throw new SchemaVisibilityException(
                    $"{Component}: the connection's search_path resolves a different copy of {state.Signature} than the one in "
                    + $"schema '{state.Schema}'. Remove the other copy or put '{state.Schema}' first on the connection's search_path.");
            }
        }
    }

    private async Task<List<FunctionState>> ReadAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.DataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(Query, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var states = new List<FunctionState>();
        while (await reader.ReadAsync(cancellationToken))
        {
            states.Add(new FunctionState(
                reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetBoolean(3), reader.GetBoolean(4), reader.GetBoolean(5)));
        }

        return states;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
