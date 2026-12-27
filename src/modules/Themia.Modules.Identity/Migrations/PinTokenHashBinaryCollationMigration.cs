using System;
using FluentMigrator;

namespace Themia.Modules.Identity.Migrations;

/// <summary>Historical migration retained as a no-op on PostgreSQL to preserve the migration ledger
/// sequence. PostgreSQL's <c>text</c> comparison is already case-sensitive, so no DDL is emitted.</summary>
[Migration(202606160002, "Themia.Identity: pin binary collation on token_hash for case-exact comparison")]
public sealed class PinTokenHashBinaryCollationMigration : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        // PostgreSQL: no-op. text/varchar comparison is already case-sensitive by default; no DDL is emitted.
        IfDatabase(p => !p.StartsWith("Postgres", StringComparison.OrdinalIgnoreCase))
            .Delegate(() => throw new NotSupportedException(
                "Themia.Identity supports only PostgreSQL. The active database provider " +
                "is not supported; add a migration branch for it."));
    }

    /// <inheritdoc />
    public override void Down()
    {
        // PostgreSQL: no-op (Up was a no-op).
    }
}
