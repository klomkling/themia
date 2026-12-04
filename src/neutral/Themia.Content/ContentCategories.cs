using Themia.Content.Internal;

namespace Themia.Content;

/// <summary>The rule for a page category, for hosts that validate one before calling the service.</summary>
public static class ContentCategories
{
    /// <summary>The longest category, in characters.</summary>
    public const int MaxLength = 50;

    /// <summary>Whether <paramref name="category"/> is lowercase letters and digits separated by single hyphens,
    /// at most <see cref="MaxLength"/> characters.</summary>
    /// <param name="category">The value to check.</param>
    public static bool IsValid(string? category) =>
        category?.Length <= MaxLength && ContentPageValidator.IsValidSlug(category);
}
