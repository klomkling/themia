using Dapper;
using Xunit;
using static Themia.Content.IntegrationTests.ContentTestData;

namespace Themia.Content.IntegrationTests;

/// <summary>Category, summary and sort order: keep/clear on save, and the public list by category (coord #0257).
/// The fixture's fallback language is th.</summary>
public abstract class ContentCategoryTests(ContentEngineFixture fixture)
{
    private static string NewCategory() => $"c-{Guid.NewGuid():N}";

    private static ContentPageSave With(
        string slug, string language, int expectedVersion, string? category, string? summary = null,
        int? sortOrder = null, bool isPublished = true) =>
        Save(slug, language, expectedVersion, isPublished: isPublished) with
        {
            Category = category,
            Summary = summary,
            SortOrder = sortOrder,
        };

    private async Task<(string? Category, string? Summary, int SortOrder)> ReadRowAsync(string slug, string language)
    {
        await using var connection = fixture.Dialect.CreateConnection();
        await connection.OpenAsync();
        var row = await connection.QuerySingleAsync<Row>(
            "SELECT category AS Category, summary AS Summary, sort_order AS SortOrder FROM content_pages " +
            "WHERE slug = @slug AND language = @language;",
            new { slug, language });
        return (row.Category, row.Summary, row.SortOrder);
    }

    private sealed class Row
    {
        public string? Category { get; set; }
        public string? Summary { get; set; }
        public int SortOrder { get; set; }
    }

    [Fact]
    public async Task Create_ShouldStoreNullAndZero_WhenTheFieldsAreEmptyOrOmitted()
    {
        var slug = NewSlug();

        await fixture.Service.SaveAsync(With(slug, "th", 0, category: "", summary: null));

        Assert.Equal((null, null, 0), await ReadRowAsync(slug, "th"));
    }

    [Fact]
    public async Task Update_ShouldKeepTheStoredValues_WhenTheFieldsAreNull()
    {
        var slug = NewSlug();
        await fixture.Service.SaveAsync(With(slug, "th", 0, "help", "Teaser", 5));

        var result = await fixture.Service.SaveAsync(Save(slug, "th", 1));

        Assert.Equal(("help", "Teaser", 5), await ReadRowAsync(slug, "th"));
        Assert.Equal("help", result.Page!.Category);
        Assert.Equal("Teaser", result.Page.Summary);
        Assert.Equal(5, result.Page.SortOrder);
    }

    [Theory]
    [InlineData("faq", null, null, "faq", "Teaser", 5)]
    [InlineData(null, "Later", null, "help", "Later", 5)]
    [InlineData(null, null, 7, "help", "Teaser", 7)]
    public async Task Update_ShouldKeepTheOtherFields_WhenOnlyOneIsSet(
        string? category, string? summary, int? sortOrder,
        string expectedCategory, string expectedSummary, int expectedSortOrder)
    {
        var slug = NewSlug();
        await fixture.Service.SaveAsync(With(slug, "th", 0, "help", "Teaser", 5));

        await fixture.Service.SaveAsync(With(slug, "th", 1, category, summary, sortOrder));

        Assert.Equal((expectedCategory, expectedSummary, expectedSortOrder), await ReadRowAsync(slug, "th"));
    }

    [Fact]
    public async Task Update_ShouldStoreNull_WhenTheTextFieldsAreEmpty()
    {
        var slug = NewSlug();
        await fixture.Service.SaveAsync(With(slug, "th", 0, "help", "Teaser", 5));

        await fixture.Service.SaveAsync(With(slug, "th", 1, category: "", summary: "", sortOrder: 0));

        Assert.Equal((null, null, 0), await ReadRowAsync(slug, "th"));
    }

    [Fact]
    public async Task Revert_ShouldKeepCategorySummaryAndSortOrder()
    {
        var slug = NewSlug();
        await fixture.Service.SaveAsync(With(slug, "th", 0, "help", "Teaser", 5));
        await fixture.Service.SaveAsync(With(slug, "th", 1, "faq", "Later", 7));

        await fixture.Service.RevertAsync(new ContentPageRevert(slug, "th", 1, 2, null, "editor-a"));

        Assert.Equal(("faq", "Later", 7), await ReadRowAsync(slug, "th"));
    }

    [Theory]
    [InlineData("Help Me", null, "category")]
    [InlineData(null, "two\nlines", "summary")]
    public async Task Save_ShouldBeInvalid_WhenAFieldBreaksItsRule(string? category, string? summary, string field)
    {
        var result = await fixture.Service.SaveAsync(With(NewSlug(), "th", 0, category, summary));

        Assert.Equal(ContentSaveOutcome.Invalid, result.Outcome);
        Assert.Equal(field, Assert.Single(result.Errors).Field);
    }

    [Fact]
    public async Task List_ShouldNotBorrowTheFallbackCategory_WhenTheRequestedRowHasNone()
    {
        var (slug, category) = (NewSlug(), NewCategory());
        await fixture.Service.SaveAsync(With(slug, "en", 0, category: null));
        await fixture.Service.SaveAsync(With(slug, "th", 0, category));

        var list = await fixture.Service.ListPublishedByCategoryAsync(category, "en", 1, 20);

        Assert.Empty(list.Items);
        Assert.Equal(0, list.Total);
    }

    [Fact]
    public async Task List_ShouldUseTheFallbackRow_WhenTheRequestedRowIsUnpublished()
    {
        var (slug, category) = (NewSlug(), NewCategory());
        await fixture.Service.SaveAsync(With(slug, "en", 0, category, isPublished: false));
        await fixture.Service.SaveAsync(With(slug, "th", 0, category, "Teaser", 3));

        var list = await fixture.Service.ListPublishedByCategoryAsync(category, "en", 1, 20);

        var item = Assert.Single(list.Items);
        Assert.Equal(new ContentCategoryEntry(slug, "th", "Title", "Teaser", 3), item);
        Assert.Equal(1, list.Total);
    }

    [Fact]
    public async Task List_ShouldFilterByThePickedRowOnly_WhenLanguagesDisagree()
    {
        var (slug, picked, other) = (NewSlug(), NewCategory(), NewCategory());
        await fixture.Service.SaveAsync(With(slug, "en", 0, picked));
        await fixture.Service.SaveAsync(With(slug, "th", 0, other));

        var inPicked = await fixture.Service.ListPublishedByCategoryAsync(picked, "en", 1, 20);
        var inOther = await fixture.Service.ListPublishedByCategoryAsync(other, "en", 1, 20);

        Assert.Equal("en", Assert.Single(inPicked.Items).Language);
        Assert.Equal(1, inPicked.Total);
        Assert.Empty(inOther.Items);
        Assert.Equal(0, inOther.Total);
    }

    [Fact]
    public async Task List_ShouldOrderBySortOrderThenSlugAndPage_AndHideUnpublished()
    {
        var category = NewCategory();
        var prefix = NewSlug();
        await fixture.Service.SaveAsync(With($"{prefix}-b", "th", 0, category, sortOrder: 1));
        await fixture.Service.SaveAsync(With($"{prefix}-c", "th", 0, category, sortOrder: 0));
        await fixture.Service.SaveAsync(With($"{prefix}-a", "th", 0, category, sortOrder: 1));
        await fixture.Service.SaveAsync(With($"{prefix}-d", "th", 0, category, isPublished: false));

        var first = await fixture.Service.ListPublishedByCategoryAsync(category, null, 1, 2);
        var second = await fixture.Service.ListPublishedByCategoryAsync(category, "xx", 2, 2);

        Assert.Equal([$"{prefix}-c", $"{prefix}-a"], first.Items.Select(i => i.Slug));
        Assert.Equal([$"{prefix}-b"], second.Items.Select(i => i.Slug));
        Assert.Equal(3, first.Total);
        Assert.Equal(3, second.Total);
    }
}

[Collection(PostgresContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresContentCategoryTests(PostgresContentFixture fixture) : ContentCategoryTests(fixture);

[Collection(MySqlContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MySqlContentCategoryTests(MySqlContentFixture fixture) : ContentCategoryTests(fixture);

[Collection(SqlServerContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SqlServerContentCategoryTests(SqlServerContentFixture fixture) : ContentCategoryTests(fixture);
