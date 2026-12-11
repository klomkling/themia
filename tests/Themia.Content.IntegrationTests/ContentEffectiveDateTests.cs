using System.Globalization;
using Xunit;
using static Themia.Content.IntegrationTests.ContentTestData;

namespace Themia.Content.IntegrationTests;

/// <summary>The hand-entered effective date: set/keep/clear on save, revisions and revert (coord #0269).</summary>
public abstract class ContentEffectiveDateTests(ContentEngineFixture fixture)
{
    private static readonly DateOnly First = new(2026, 9, 12);
    private static readonly DateOnly Second = new(2027, 1, 31);

    private static ContentPageSave Dated(string slug, int expectedVersion, ContentDateChange? date) =>
        Save(slug, "th", expectedVersion) with { EffectiveDate = date };

    private async Task<DateOnly?> StoredAsync(string slug) =>
        (await fixture.Service.GetForEditAsync(slug, "th"))!.EffectiveDate;

    private async Task<IReadOnlyList<DateOnly?>> HistoryAsync(string slug) =>
        (await fixture.Service.GetRevisionsAsync(slug, "th", 1, 10)).Items
            .OrderBy(r => r.Version).Select(r => r.EffectiveDate).ToList();

    [Fact]
    public async Task Create_ShouldStoreTheDate_OnThePageAndItsRevision()
    {
        var slug = NewSlug();

        var result = await fixture.Service.SaveAsync(Dated(slug, 0, ContentDateChange.Set(First)));

        Assert.Equal(First, result.Page!.EffectiveDate);
        Assert.Equal(First, (await fixture.Service.GetPublishedAsync(slug, "th"))!.EffectiveDate);
        Assert.Equal([First], await HistoryAsync(slug));
    }

    [Fact]
    public async Task Create_ShouldStoreNoDate_WhenOmitted()
    {
        var slug = NewSlug();

        await fixture.Service.SaveAsync(Dated(slug, 0, date: null));

        Assert.Null(await StoredAsync(slug));
    }

    [Fact]
    public async Task Update_ShouldKeepThenClear_AndSnapshotEachVersion()
    {
        var slug = NewSlug();
        await fixture.Service.SaveAsync(Dated(slug, 0, ContentDateChange.Set(First)));

        await fixture.Service.SaveAsync(Dated(slug, 1, date: null));
        var cleared = await fixture.Service.SaveAsync(Dated(slug, 2, ContentDateChange.Clear));

        Assert.Equal(3, cleared.Page!.CurrentVersion);
        Assert.Null(cleared.Page.EffectiveDate);
        Assert.Equal([First, First, null], await HistoryAsync(slug));
    }

    [Fact]
    public async Task Update_ShouldRefuseAStaleVersion_AndLeaveTheDate()
    {
        var slug = NewSlug();
        await fixture.Service.SaveAsync(Dated(slug, 0, ContentDateChange.Set(First)));
        await fixture.Service.SaveAsync(Dated(slug, 1, date: null));

        var result = await fixture.Service.SaveAsync(Dated(slug, 1, ContentDateChange.Set(Second)));

        Assert.Equal(ContentSaveOutcome.Conflict, result.Outcome);
        Assert.Equal(First, await StoredAsync(slug));
    }

    [Fact]
    public async Task Save_ShouldRefuseAYearBelowTheDatabaseFloor()
    {
        var result = await fixture.Service.SaveAsync(Dated(NewSlug(), 0, ContentDateChange.Set(new DateOnly(999, 12, 31))));

        Assert.Equal(ContentSaveOutcome.Invalid, result.Outcome);
        Assert.Equal("effectiveDate", Assert.Single(result.Errors).Field);
    }

    [Fact]
    public async Task Revert_ShouldRestoreTheDateTheVersionCarried_IncludingNone()
    {
        var slug = NewSlug();
        await fixture.Service.SaveAsync(Dated(slug, 0, date: null));
        await fixture.Service.SaveAsync(Dated(slug, 1, ContentDateChange.Set(First)));
        await fixture.Service.SaveAsync(Dated(slug, 2, ContentDateChange.Set(Second)));

        var toFirst = await fixture.Service.RevertAsync(new ContentPageRevert(slug, "th", 2, 3, null, "editor-a"));
        var toNone = await fixture.Service.RevertAsync(new ContentPageRevert(slug, "th", 1, 4, null, "editor-a"));

        Assert.Equal(First, toFirst.Page!.EffectiveDate);
        Assert.Null(toNone.Page!.EffectiveDate);
        Assert.Null(await StoredAsync(slug));
    }

    [Fact]
    public async Task Save_ShouldStoreTheSameDate_UnderABuddhistCalendarCulture()
    {
        var slug = NewSlug();
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            await fixture.Service.SaveAsync(Dated(slug, 0, ContentDateChange.Set(First)));
            await fixture.Service.SaveAsync(Dated(slug, 1, date: null));

            Assert.Equal(First, await StoredAsync(slug));
            Assert.Equal([First, First], await HistoryAsync(slug));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}

[Collection(PostgresContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresContentEffectiveDateTests(PostgresContentFixture fixture) : ContentEffectiveDateTests(fixture);

[Collection(MySqlContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MySqlContentEffectiveDateTests(MySqlContentFixture fixture) : ContentEffectiveDateTests(fixture);

[Collection(SqlServerContentCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SqlServerContentEffectiveDateTests(SqlServerContentFixture fixture) : ContentEffectiveDateTests(fixture);
