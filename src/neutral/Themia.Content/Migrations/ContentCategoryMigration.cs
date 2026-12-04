using FluentMigrator;

namespace Themia.Content.Migrations;

/// <summary>Adds <c>category</c>, <c>summary</c> and <c>sort_order</c> to <c>content_pages</c>. Existing rows become
/// uncategorised with sort order 0.</summary>
[Migration(202612040001, "Themia.Content: add category, summary and sort_order to content_pages")]
public sealed class ContentCategoryMigration : Migration
{
    private const string Index = "ix_content_pages_published_language";

    /// <inheritdoc />
    public override void Up()
    {
        // Each object is guarded on its own: MySQL DDL is not transactional, so a run can die between any two.
        if (!Has("category"))
        {
            Create.Column("category").OnTable(ContentSchemaMigration.PagesTable).AsString(50).Nullable();
        }

        if (!Has("summary"))
        {
            Create.Column("summary").OnTable(ContentSchemaMigration.PagesTable).AsString(500).Nullable();
        }

        if (!Has("sort_order"))
        {
            Create.Column("sort_order").OnTable(ContentSchemaMigration.PagesTable).AsInt32().NotNullable().WithDefaultValue(0);
        }

        // Serves the list's pick: published rows of the requested and fallback languages.
        if (!Schema.Table(ContentSchemaMigration.PagesTable).Index(Index).Exists())
        {
            Create.Index(Index)
                .OnTable(ContentSchemaMigration.PagesTable)
                .OnColumn("is_published").Ascending()
                .OnColumn("language").Ascending();
        }
    }

    /// <inheritdoc />
    public override void Down()
    {
        Delete.Index(Index).OnTable(ContentSchemaMigration.PagesTable);
        Delete.Column("category").Column("summary").Column("sort_order").FromTable(ContentSchemaMigration.PagesTable);
    }

    private bool Has(string column) => Schema.Table(ContentSchemaMigration.PagesTable).Column(column).Exists();
}
