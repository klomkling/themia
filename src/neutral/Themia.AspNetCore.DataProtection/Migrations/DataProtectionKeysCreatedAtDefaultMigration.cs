using FluentMigrator;

namespace Themia.AspNetCore.DataProtection.Migrations;

/// <summary>
/// Gives <c>data_protection_keys.created_at</c> a server-clock UTC default.
/// </summary>
/// <remarks>
/// coord #0096. The column has always been <c>NOT NULL</c> with no default, which is invisible to Themia —
/// <see cref="IDataProtectionKeyDialect.InsertSql"/> always supplies the value explicitly — and visible to
/// anyone else. A consumer who created this table before adopting the module may well have declared a
/// default (the reported one did), and the guard in
/// <see cref="DataProtectionKeysMigration"/> adopts either shape without comment. So whether an INSERT that
/// omits <c>created_at</c> succeeds or fails depends on which of two histories a database happened to have,
/// and nothing records which.
/// <para>
/// A separate migration rather than an edit to <see cref="DataProtectionKeysMigration"/>: that one is
/// deployed, and deployed migrations are not edited. Fresh databases run both in order and end in the same
/// state as upgraded ones, which is the point.
/// </para>
/// <para>
/// <b>The default is UTC on every engine</b>, matching what the dialect already writes —
/// <c>now() AT TIME ZONE 'utc'</c>. A local-clock default
/// such as PostgreSQL's bare <c>NOW()</c> would put local timestamps in a column whose existing rows are
/// UTC, which is worse than having no default at all: the rows are indistinguishable afterwards.
/// </para>
/// <para>
/// Replay-safe, like everything else here (coord #0096): PostgreSQL's <c>SET DEFAULT</c> is idempotent
/// by nature.
/// </para>
/// </remarks>
[Migration(202608220001, "Themia.AspNetCore.DataProtection: default data_protection_keys.created_at to UTC now")]
public sealed class DataProtectionKeysCreatedAtDefaultMigration : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        // LOCKSTEP with the guard below and with DataProtectionKeysMigration's provider list: three
        // parallel whitelists that must agree. Adding a provider to one without the others leaves it
        // either throwing or silently unhandled.
        IfDatabase("postgresql").Delegate(() => Execute.Sql(
            "ALTER TABLE data_protection_keys ALTER COLUMN created_at SET DEFAULT (now() AT TIME ZONE 'utc');"));

        IfDatabase(p => !p.StartsWith("Postgres", StringComparison.OrdinalIgnoreCase))
            .Delegate(() => throw new NotSupportedException(
                "Themia.AspNetCore.DataProtection supports only PostgreSQL. " +
                "The active database provider is not supported; add a migration branch for it."));
    }

    /// <inheritdoc />
    public override void Down()
    {
        IfDatabase("postgresql").Delegate(() => Execute.Sql(
            "ALTER TABLE data_protection_keys ALTER COLUMN created_at DROP DEFAULT;"));
    }
}
