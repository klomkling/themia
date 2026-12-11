namespace Themia.Content;

/// <summary>An explicit change to a page's effective date. A save that carries no change (a null
/// <c>ContentDateChange?</c>, which is also what <c>default</c> gives there) keeps the stored date.</summary>
/// <param name="Date">The date to store, or null to remove the stored one.</param>
public readonly record struct ContentDateChange(DateOnly? Date)
{
    /// <summary>Removes the stored date.</summary>
    public static ContentDateChange Clear => new(null);

    /// <summary>Stores <paramref name="date"/>.</summary>
    /// <param name="date">The effective date.</param>
    /// <returns>The change.</returns>
    public static ContentDateChange Set(DateOnly date) => new(date);
}
