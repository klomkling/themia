using FluentMigrator;

namespace Themia.Content.Migrations;

/// <summary>Adds the hand-entered effective date to pages and their revisions. Nullable, no backfill.</summary>
[Migration(202612110001, "Themia.Content: add effective_date to content_pages and content_page_revisions")]
public sealed class ContentEffectiveDateMigration : Migration
{
    private const string Column = "effective_date";

    /// <inheritdoc />
    public override void Up()
    {
        // Each table is guarded on its own: MySQL DDL is not transactional, so a run can die between the two.
        foreach (var table in new[] { ContentSchemaMigration.PagesTable, ContentSchemaMigration.RevisionsTable })
        {
            if (!Schema.Table(table).Column(Column).Exists())
            {
                Create.Column(Column).OnTable(table).AsDate().Nullable();
            }
        }
    }

    /// <inheritdoc />
    public override void Down()
    {
        Delete.Column(Column).FromTable(ContentSchemaMigration.PagesTable);
        Delete.Column(Column).FromTable(ContentSchemaMigration.RevisionsTable);
    }
}
