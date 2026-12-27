using FluentMigrator;
using FluentMigrator.Builders.Create.Table;

namespace Themia.Modules.Pdf.Migrations;

/// <summary>Creates the <c>pdf_templates</c> table (no schema) with per-tenant + global filtered unique
/// indexes on the resolution key, on PostgreSQL. FluentMigrator is the single DDL
/// authority for both the EF and Dapper data layers (DECISION #6).</summary>
[Migration(202607070001, "Themia.Pdf: create pdf_templates table")]
public sealed class PdfTemplateSchemaMigration : Migration
{
    /// <summary>Maps a datetime column to the engine-appropriate type. PostgreSQL uses
    /// <c>datetimeoffset</c> (mapped to <c>timestamptz</c>), matching EF's
    /// DateTimeOffset mapping.</summary>
    private delegate ICreateTableColumnOptionOrWithColumnSyntax DateTimeType(ICreateTableColumnAsTypeSyntax column);

    /// <inheritdoc />
    public override void Up()
    {
        // Replay-safe (coord #0078): Themia migrations moved off FluentMigrator's shared VersionInfo onto a
        // per-assembly ledger, so each replays once on an existing database. All objects here are created
        // as one block, so the anchor table's presence is the whole migration's presence.
        if (Schema.Table("pdf_templates").Exists())
        {
            return;
        }

        IfDatabase("postgresql").Delegate(() => CreateTable(c => c.AsDateTimeOffset()));

        // Filtered unique indexes are not expressible via the fluent API, so they are emitted as raw SQL
        // with the reserved-word `key` column quoted.
        IfDatabase("postgresql").Delegate(() => CreateFilteredUniqueIndexes("\"key\"", "false"));

        IfDatabase(p => !p.StartsWith("Postgres", StringComparison.OrdinalIgnoreCase))
            .Delegate(() => throw new NotSupportedException(
                "Themia.Modules.Pdf supports only PostgreSQL. The active " +
                "database provider is not supported; add a migration branch for it."));
    }

    /// <inheritdoc />
    public override void Down() => Delete.Table("pdf_templates");

    private void CreateTable(DateTimeType dt)
    {
        var t = Create.Table("pdf_templates")
            .WithColumn("id").AsGuid().PrimaryKey()
            .WithColumn("tenant_id").AsString(100).Nullable()
            .WithColumn("key").AsString(200).NotNullable()
            .WithColumn("body").AsString(int.MaxValue).NotNullable()
            .WithColumn("name").AsString(400).Nullable()
            .WithColumn("description").AsString(int.MaxValue).Nullable();

        dt(t.WithColumn("created_at")).NotNullable();
        t.WithColumn("created_by").AsString(100).Nullable();
        dt(t.WithColumn("last_modified_at")).Nullable();
        t.WithColumn("last_modified_by").AsString(100).Nullable();
        t.WithColumn("is_deleted").AsBoolean().NotNullable().WithDefaultValue(false);
        dt(t.WithColumn("deleted_at")).Nullable();
        t.WithColumn("deleted_by").AsString(100).Nullable();
        dt(t.WithColumn("restored_at")).Nullable();
        t.WithColumn("restored_by").AsString(100).Nullable();
    }

    /// <summary>Emits the per-tenant and global filtered unique indexes on the resolution key,
    /// excluding soft-deleted rows so a deleted key can be re-created. <paramref name="keyColumn"/> is
    /// the quoted <c>key</c> identifier (<c>"key"</c> on PostgreSQL — <c>key</c> is a reserved word).
    /// <paramref name="falseLiteral"/> is the engine's boolean-false literal (<c>false</c> on
    /// PostgreSQL).</summary>
    private void CreateFilteredUniqueIndexes(string keyColumn, string falseLiteral)
    {
        Execute.Sql($"CREATE UNIQUE INDEX ux_pdf_templates_tenant_key ON pdf_templates (tenant_id, {keyColumn}) WHERE tenant_id IS NOT NULL AND is_deleted = {falseLiteral};");
        Execute.Sql($"CREATE UNIQUE INDEX ux_pdf_templates_global_key ON pdf_templates ({keyColumn}) WHERE tenant_id IS NULL AND is_deleted = {falseLiteral};");
    }
}
