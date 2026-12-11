using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace Themia.Content.SqlServer;

/// <summary>SQL Server implementation of <see cref="IContentPageDialect"/> (Microsoft.Data.SqlClient).</summary>
/// <remarks>
/// <para>With <c>XACT_ABORT OFF</c> — the ADO.NET default for a connection opened via
/// <see cref="System.Data.Common.DbConnection.BeginTransactionAsync(System.Data.IsolationLevel, System.Threading.CancellationToken)"/> —
/// a duplicate-key error does not doom the enclosing transaction, so <c>ContentPageService</c>'s savepoint
/// rollback on the create path is harmless but not load-bearing on this engine: the transaction could keep going
/// without it. A server- or session-level <c>XACT_ABORT ON</c> (for example set via <c>user options</c>) changes
/// that — a duplicate key then rolls back the whole transaction, and the create path would fault instead of
/// returning <c>Conflict</c>, because there would be nothing left to roll back to and no page left to read back.</para>
/// </remarks>
public sealed class SqlServerContentDialect : IContentPageDialect
{
    private const int UniqueConstraintViolation = 2627;
    private const int DuplicateKeyInUniqueIndex = 2601;

    private const string PageColumns =
        "id AS Id, slug AS Slug, language AS Language, title AS Title, markdown AS Markdown, " +
        "current_version AS CurrentVersion, is_published AS IsPublished, created_at AS CreatedAt, " +
        "updated_at AS UpdatedAt, updated_by AS UpdatedBy, category AS Category, summary AS Summary, sort_order AS SortOrder, " +
        "effective_date AS EffectiveDate";

    private const string RevisionColumns =
        "r.version AS Version, r.title AS Title, r.markdown AS Markdown, r.change_summary AS ChangeSummary, " +
        "r.created_at AS CreatedAt, r.created_by AS CreatedBy, r.effective_date AS EffectiveDate";

    private readonly string connectionString;

    /// <summary>Creates the dialect over <paramref name="connectionString"/>.</summary>
    /// <param name="connectionString">SQL Server connection string.</param>
    public SqlServerContentDialect(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        this.connectionString = connectionString;
    }

    /// <inheritdoc />
    public DbConnection CreateConnection() => new SqlConnection(connectionString);

    /// <inheritdoc />
    public bool IsDuplicateKey(DbException exception) =>
        exception is SqlException { Number: UniqueConstraintViolation or DuplicateKeyInUniqueIndex };

    /// <inheritdoc />
    public string InsertPageSql => """
        INSERT INTO content_pages (slug, language, title, markdown, current_version, is_published, created_at, updated_at, updated_by, effective_date)
        VALUES (@Slug, @Language, @Title, @Markdown, 1, @IsPublished, @Now, @Now, @EditorId, CAST(@EffectiveDate AS date));
        """;

    /// <inheritdoc />
    public string ImportPageSql => """
        INSERT INTO content_pages (slug, language, title, markdown, current_version, is_published, created_at, updated_at, updated_by)
        VALUES (@Slug, @Language, @Title, @Markdown, @CurrentVersion, @IsPublished, @CreatedAt, @UpdatedAt, @UpdatedBy);
        """;

    /// <inheritdoc />
    public string UpdatePageIfVersionSql => """
        UPDATE content_pages
           SET title = @Title, markdown = @Markdown, is_published = @IsPublished,
               current_version = @ExpectedVersion + 1, updated_at = @Now, updated_by = @EditorId,
               effective_date = CASE WHEN @EffectiveDateSet = 1 THEN CAST(@EffectiveDate AS date) ELSE effective_date END
         WHERE slug = @Slug AND language = @Language AND current_version = @ExpectedVersion;
        """;

    /// <inheritdoc />
    public string InsertRevisionSql => """
        INSERT INTO content_page_revisions (page_id, version, title, markdown, change_summary, created_at, created_by, effective_date)
        VALUES (@PageId, @Version, @Title, @Markdown, @ChangeSummary, @CreatedAt, @CreatedBy, CAST(@EffectiveDate AS date));
        """;

    /// <inheritdoc />
    public string SelectPageSql =>
        $"SELECT {PageColumns} FROM content_pages WHERE slug = @Slug AND language = @Language;";

    /// <inheritdoc />
    public string SelectPublishedSql => $"""
        SELECT TOP (1) {PageColumns} FROM content_pages
         WHERE slug = @Slug AND is_published = 1 AND language IN (@Language, @Fallback)
         ORDER BY CASE WHEN language = @Language THEN 0 ELSE 1 END;
        """;

    /// <inheritdoc />
    public string SelectRevisionSql => $"""
        SELECT {RevisionColumns}
          FROM content_page_revisions r JOIN content_pages p ON p.id = r.page_id
         WHERE p.slug = @Slug AND p.language = @Language AND r.version = @Version;
        """;

    /// <inheritdoc />
    public string ListPagesSql => """
        SELECT slug AS Slug, language AS Language, title AS Title, current_version AS CurrentVersion,
               is_published AS IsPublished, updated_at AS UpdatedAt, updated_by AS UpdatedBy,
               category AS Category, summary AS Summary, sort_order AS SortOrder
          FROM content_pages
         ORDER BY slug, language
        OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
        """;

    /// <inheritdoc />
    public string CountPagesSql => "SELECT COUNT_BIG(*) FROM content_pages;";

    /// <inheritdoc />
    public string ListRevisionsSql => $"""
        SELECT {RevisionColumns}
          FROM content_page_revisions r JOIN content_pages p ON p.id = r.page_id
         WHERE p.slug = @Slug AND p.language = @Language
         ORDER BY r.version DESC
        OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
        """;

    /// <inheritdoc />
    public string CountRevisionsSql => """
        SELECT COUNT_BIG(*) FROM content_page_revisions r JOIN content_pages p ON p.id = r.page_id
         WHERE p.slug = @Slug AND p.language = @Language;
        """;


    // Pick one row per slug first (requested language, else fallback), then filter by that row's category.
    private const string PickedInCategory = """
          FROM (SELECT slug, language, title, summary, sort_order, category,
                       ROW_NUMBER() OVER (PARTITION BY slug ORDER BY CASE WHEN language = @Language THEN 0 ELSE 1 END) AS pick
                  FROM content_pages
                 WHERE is_published = 1 AND language IN (@Language, @Fallback)) AS picked
         WHERE pick = 1 AND category = @Category
        """;

    /// <inheritdoc />
    public string ListPublishedByCategorySql => $"""
        SELECT slug AS Slug, language AS Language, title AS Title, summary AS Summary, sort_order AS SortOrder
        {PickedInCategory}
         ORDER BY sort_order, slug
         OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
        """;

    /// <inheritdoc />
    public string CountPublishedByCategorySql => $"SELECT COUNT(*) {PickedInCategory};";

    /// <inheritdoc />
    public string SetPageListingSql => """
        UPDATE content_pages
           SET category = CASE WHEN @CategorySet = 1 THEN @Category ELSE category END,
               summary = CASE WHEN @SummarySet = 1 THEN @Summary ELSE summary END,
               sort_order = CASE WHEN @SortOrderSet = 1 THEN @SortOrder ELSE sort_order END
         WHERE slug = @Slug AND language = @Language;
        """;
}
