using System.Text;
using Xunit;

namespace Themia.Content.AspNetCore.Tests;

public class ContentCategorySaveEndpointTests
{
    private const string Prefix = "/api/v1/admin/content";

    private static async Task<ContentPageSave> PutAsync(string json)
    {
        var service = new FakeContentPageService();
        var options = new ContentAdminOptions { Authorize = _ => Task.FromResult(true) };
        var client = await ContentTestServer.StartAsync(service, e => e.MapThemiaContentAdminEndpoints(options, Prefix));
        using var request = new HttpRequestMessage(HttpMethod.Put, Prefix + "/pages/terms/th")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(ContentTestServer.UserHeader, "user-7");
        await client.SendAsync(request);
        return Assert.IsType<ContentPageSave>(service.LastSave);
    }

    [Fact]
    public async Task Put_ShouldPassCategorySummaryAndSortOrderToTheService()
    {
        var save = await PutAsync(
            """{"title":"T","markdown":"# T","isPublished":true,"expectedVersion":1,"category":"help","summary":"S","sortOrder":4}""");

        Assert.Equal(("help", "S", (int?)4), (save.Category, save.Summary, save.SortOrder));
    }

    [Fact]
    public async Task Put_ShouldLeaveThemNull_WhenTheBodyOmitsThem()
    {
        var save = await PutAsync("""{"title":"T","markdown":"# T","isPublished":true,"expectedVersion":1}""");

        Assert.Equal(((string?)null, (string?)null, (int?)null), (save.Category, save.Summary, save.SortOrder));
    }
}
