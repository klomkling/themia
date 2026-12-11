namespace Themia.Content.AspNetCore;

/// <summary>What an anonymous reader gets for a page. It leaves out <see cref="ContentPage.UpdatedBy"/> (an admin's
/// id), <see cref="ContentPage.IsPublished"/> and <see cref="ContentPage.CreatedAt"/>, which only the admin routes serve.</summary>
internal sealed record PublicContentPage(
    string Slug, string Language, string Title, string Markdown, int CurrentVersion, DateTimeOffset UpdatedAt, DateOnly? EffectiveDate)
{
    public static PublicContentPage From(ContentPage page) =>
        new(page.Slug, page.Language, page.Title, page.Markdown, page.CurrentVersion, page.UpdatedAt, page.EffectiveDate);
}
