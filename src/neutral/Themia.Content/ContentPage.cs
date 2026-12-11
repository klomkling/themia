namespace Themia.Content;

/// <summary>A content page in one language, as it currently stands.</summary>
/// <param name="Slug">The URL key, lowercase letters and digits separated by single hyphens.</param>
/// <param name="Language">The normalised language.</param>
/// <param name="Title">The page title.</param>
/// <param name="Markdown">The page body.</param>
/// <param name="CurrentVersion">The version of the latest revision; the value an editor sends back as its expected version.</param>
/// <param name="IsPublished">Whether readers are served this page.</param>
/// <param name="CreatedAt">When the page was first saved.</param>
/// <param name="UpdatedAt">When the page was last saved.</param>
/// <param name="UpdatedBy">Who last saved it, as supplied by the consumer.</param>
public sealed record ContentPage(
    string Slug, string Language, string Title, string Markdown, int CurrentVersion, bool IsPublished,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? UpdatedBy)
{
    /// <summary>The category key, or <see langword="null"/> when uncategorised.</summary>
    public string? Category { get; init; }

    /// <summary>A public plain-text teaser (not markdown; render it as text).</summary>
    public string? Summary { get; init; }

    /// <summary>The position in a category list; lower comes first.</summary>
    public int SortOrder { get; init; }

    /// <summary>The effective date an editor entered, or null for none. Never derived from a timestamp.</summary>
    public DateOnly? EffectiveDate { get; init; }
}

/// <summary>A content page without its body, for lists.</summary>
/// <param name="Slug">The URL key.</param>
/// <param name="Language">The normalised language.</param>
/// <param name="Title">The page title.</param>
/// <param name="CurrentVersion">The version of the latest revision.</param>
/// <param name="IsPublished">Whether readers are served this page.</param>
/// <param name="UpdatedAt">When the page was last saved.</param>
/// <param name="UpdatedBy">Who last saved it.</param>
public sealed record ContentPageSummary(
    string Slug, string Language, string Title, int CurrentVersion, bool IsPublished, DateTimeOffset UpdatedAt, string? UpdatedBy)
{
    /// <summary>The category key, or <see langword="null"/> when uncategorised.</summary>
    public string? Category { get; init; }

    /// <summary>A public plain-text teaser (not markdown; render it as text).</summary>
    public string? Summary { get; init; }

    /// <summary>The position in a category list; lower comes first.</summary>
    public int SortOrder { get; init; }
}

/// <summary>One published page in a category list.</summary>
/// <param name="Slug">The URL key.</param>
/// <param name="Language">The language of the row served: the requested one, else the fallback.</param>
/// <param name="Title">The page title.</param>
/// <param name="Summary">A public plain-text teaser, or <see langword="null"/>.</param>
/// <param name="SortOrder">The position in the list; lower comes first.</param>
public sealed record ContentCategoryEntry(string Slug, string Language, string Title, string? Summary, int SortOrder);

/// <summary>One immutable revision of a page.</summary>
/// <param name="Version">The version this revision created.</param>
/// <param name="Title">The title at that version.</param>
/// <param name="Markdown">The body at that version.</param>
/// <param name="ChangeSummary">The author's note, if any.</param>
/// <param name="CreatedAt">When the revision was written.</param>
/// <param name="CreatedBy">Who wrote it.</param>
public sealed record ContentPageRevision(
    int Version, string Title, string Markdown, string? ChangeSummary, DateTimeOffset CreatedAt, string? CreatedBy)
{
    /// <summary>The effective date this version carried, or null for none.</summary>
    public DateOnly? EffectiveDate { get; init; }
}
