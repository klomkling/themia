using System.Globalization;

namespace Themia.Content.Internal;

/// <summary>The key of one page.</summary>
internal readonly record struct PageKey(string Slug, string Language);

// Dates cross the driver as text one way (CAST in SQL) and as DateTime the other, so no driver's DateOnly support is assumed.
internal static class SqlDate
{
    // Invariant: a th-TH current culture would otherwise write the Buddhist year.
    public static string? Write(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // A date column arrives as DateOnly from Npgsql and as DateTime from the other two drivers.
    public static DateOnly? Read(object? value) => value switch
    {
        null => null,
        DateOnly date => date,
        DateTime dateTime => DateOnly.FromDateTime(dateTime),
        _ => throw new InvalidOperationException($"A date column returned {value.GetType().Name}."),
    };
}

/// <summary>One <c>content_pages</c> row, bound by the dialect's column aliases.</summary>
internal sealed class ContentPageRow
{
    public long Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Markdown { get; set; } = string.Empty;
    public int CurrentVersion { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public string? Category { get; set; }
    public string? Summary { get; set; }
    public int SortOrder { get; set; }
    public object? EffectiveDate { get; set; }

    public ContentPage ToPage() =>
        new(Slug, Language, Title, Markdown, CurrentVersion, IsPublished, CreatedAt, UpdatedAt, UpdatedBy)
        {
            Category = Category,
            Summary = Summary,
            SortOrder = SortOrder,
            EffectiveDate = SqlDate.Read(EffectiveDate),
        };
}

/// <summary>One page-summary row.</summary>
internal sealed class ContentPageSummaryRow
{
    public string Slug { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int CurrentVersion { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public string? Category { get; set; }
    public string? Summary { get; set; }
    public int SortOrder { get; set; }

    public ContentPageSummary ToSummary() =>
        new(Slug, Language, Title, CurrentVersion, IsPublished, UpdatedAt, UpdatedBy)
        {
            Category = Category,
            Summary = Summary,
            SortOrder = SortOrder,
        };
}

/// <summary>One <c>content_page_revisions</c> row.</summary>
internal sealed class ContentRevisionRow
{
    public int Version { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Markdown { get; set; } = string.Empty;
    public string? ChangeSummary { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }

    public object? EffectiveDate { get; set; }

    public ContentPageRevision ToRevision() =>
        new(Version, Title, Markdown, ChangeSummary, CreatedAt, CreatedBy) { EffectiveDate = SqlDate.Read(EffectiveDate) };
}

/// <summary>One category-list row.</summary>
internal sealed class ContentCategoryRow
{
    public string Slug { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public int SortOrder { get; set; }

    public ContentCategoryEntry ToEntry() => new(Slug, Language, Title, Summary, SortOrder);
}
