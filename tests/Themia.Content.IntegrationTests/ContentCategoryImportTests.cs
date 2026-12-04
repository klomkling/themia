using Xunit;
using static Themia.Content.IntegrationTests.ContentTestData;

namespace Themia.Content.IntegrationTests;

public abstract class ContentCategoryImportTests(ContentEngineFixture fixture)
{
    private static ContentPageImport Page(string slug, string? category, string? summary, int sortOrder)
    {
        var at = new DateTimeOffset(2026, 8, 19, 2, 0, 0, TimeSpan.Zero);
        return new ContentPageImport(slug, "th", "T", "# T", 1, true, at, at, null,
            [new ContentRevisionImport(1, "T", "# T", null, null, at)])
        {
            Category = category,
            Summary = summary,
            SortOrder = sortOrder,
        };
    }

    [Fact]
    public async Task Import_ShouldStoreCategorySummaryAndSortOrder()
    {
        await fixture.ClearContentAsync();
        var slug = NewSlug();

        var result = await fixture.Importer.ImportAsync([Page(slug, "help", "S", 3)]);

        Assert.Equal(ContentImportOutcome.Imported, result.Outcome);
        var page = (await fixture.Service.GetForEditAsync(slug, "th"))!;
        Assert.Equal(("help", "S", 3), (page.Category, page.Summary, page.SortOrder));
    }

    [Fact]
    public async Task Import_ShouldStoreNull_ForEmptyCategoryAndSummary()
    {
        await fixture.ClearContentAsync();
        var slug = NewSlug();

        await fixture.Importer.ImportAsync([Page(slug, "", "", 0)]);

        var page = (await fixture.Service.GetForEditAsync(slug, "th"))!;
        Assert.Equal(((string?)null, (string?)null, 0), (page.Category, page.Summary, page.SortOrder));
    }

    [Theory]
    [InlineData("Help Me", null, ContentImportRule.InvalidSlugOrLanguage)]
    [InlineData("help", "two\nlines", ContentImportRule.InvalidSlugOrLanguage)]
    public async Task Import_ShouldRefuseAnInvalidCategoryOrSummary(string category, string? summary, ContentImportRule expected)
    {
        await fixture.ClearContentAsync();

        var result = await fixture.Importer.ImportAsync([Page(NewSlug(), category, summary, 0)]);

        Assert.Equal(ContentImportOutcome.Invalid, result.Outcome);
        Assert.Equal(expected, Assert.Single(result.Violations).Rule);
    }
}

[Collection(PostgresContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresContentCategoryImportTests(PostgresContentFixture fixture) : ContentCategoryImportTests(fixture);

[Collection(MySqlContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MySqlContentCategoryImportTests(MySqlContentFixture fixture) : ContentCategoryImportTests(fixture);

[Collection(SqlServerContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SqlServerContentCategoryImportTests(SqlServerContentFixture fixture) : ContentCategoryImportTests(fixture);
