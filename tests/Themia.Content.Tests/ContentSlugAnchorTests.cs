using Xunit;

namespace Themia.Content.Tests;

public class ContentSlugAnchorTests
{
    [Theory]
    [InlineData("help\n")]
    [InlineData("help\r\n")]
    [InlineData("\nhelp")]
    public void IsValid_ShouldRefuseACategoryWithALineBreak(string category) =>
        Assert.False(ContentCategories.IsValid(category));
}
