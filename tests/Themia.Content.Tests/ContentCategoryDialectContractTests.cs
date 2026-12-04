using System.Text.RegularExpressions;
using Xunit;

namespace Themia.Content.Tests;

public class ContentCategoryDialectContractTests
{
    private static readonly Regex Parameter = new("@([A-Za-z][A-Za-z0-9]*)", RegexOptions.CultureInvariant);

    [Theory]
    [MemberData(nameof(ContentDialectContractTests.Dialects), MemberType = typeof(ContentDialectContractTests))]
    public void CategoryStatements_ShouldBindExactlyTheServicesParameters(IContentPageDialect dialect)
    {
        AssertBinds(dialect.SetPageListingSql,
            "Slug", "Language", "CategorySet", "Category", "SummarySet", "Summary", "SortOrderSet", "SortOrder");
        AssertBinds(dialect.ListPublishedByCategorySql, "Category", "Language", "Fallback", "Offset", "Limit");
        AssertBinds(dialect.CountPublishedByCategorySql, "Category", "Language", "Fallback");
    }

    private static void AssertBinds(string sql, params string[] expected)
    {
        var bound = Parameter.Matches(sql).Select(m => m.Groups[1].Value).Distinct().Order().ToArray();
        Assert.Equal(expected.Order(), bound);
    }
}
