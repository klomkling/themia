using FluentMigrator;

namespace Themia.SecondFactor.PostgreSql.Migrations;

/// <summary>
/// Pins the search path of the two reset functions (coord #0253). <c>SET search_path FROM CURRENT</c> stored the migration
/// session's path, which never named <c>pg_temp</c> (so the caller's temp schema was searched first) and may hold
/// <c>"$user"</c> (so a schema named after the calling role was searched next). A caller with only EXECUTE could shadow
/// <c>second_factor_audit</c> and get an unaudited wipe. The path becomes <c>pg_catalog, &lt;the schema of the real tables&gt;, pg_temp</c>.
/// The schema is read from the catalog, never from configuration. <c>ALTER FUNCTION</c> keeps the function's identity, owner and
/// grants, and never creates a second copy. Fails loudly if the tables or functions are not where this migration expects them.
/// </summary>
[Migration(202611300001, "Themia.SecondFactor: pin the reset functions' search_path to pg_catalog, the table schema, pg_temp")]
public sealed class SecondFactorResetSearchPathMigration : Migration
{
    private const string Sql = """
        DO $do$
        DECLARE
            s text;
            fn text;
        BEGIN
            SELECT n.nspname INTO s
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE c.oid = to_regclass('second_factor_audit');

            IF s IS NULL OR s LIKE 'pg_temp%' THEN
                RAISE EXCEPTION 'second_factor_audit was not found in a permanent schema on the current search_path; run the second-factor migrations first';
            END IF;

            FOREACH fn IN ARRAY ARRAY[
                'second_factor_reset_user(text,text,text,text,text,timestamptz)',
                'second_factor_break_glass_reset(text,text,text)']
            LOOP
                IF to_regprocedure(format('%I.%s', s, fn)) IS NULL THEN
                    RAISE EXCEPTION 'function % was not found in schema %', fn, s;
                END IF;
                EXECUTE format('ALTER FUNCTION %I.%s SET search_path = pg_catalog, %I, pg_temp', s, fn, s);
            END LOOP;
        END
        $do$;
        """;

    /// <inheritdoc />
    public override void Up() => Execute.Sql(Sql);

    // Restoring a search path that lets a caller shadow the tables is never wanted.
    /// <inheritdoc />
    public override void Down()
    {
    }
}
