using System.Net;
using System.Text.Json;
using Xunit;

namespace Themia.Content.AspNetCore.Tests;

public class ContentCategoryEndpointTests
{
    private static async Task<(HttpResponseMessage Response, CategoryService Service)> GetAsync(string query)
    {
        var service = new CategoryService();
        var client = await ContentTestServer.StartAsync(service, e => e.MapThemiaContentPublicEndpoints("/api/v1/pages"));
        return (await client.GetAsync("/api/v1/pages" + query), service);
    }

    [Fact]
    public async Task List_ShouldReturnTheItemsWithPagingMeta()
    {
        var (response, service) = await GetAsync("?category=help&lang=xx&page=2&limit=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("help", "xx", 2, 5), service.Last);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var item = Assert.Single(json.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal(["language", "slug", "sortOrder", "summary", "title"], item.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(11, json.RootElement.GetProperty("meta").GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?category=")]
    [InlineData("?category=Help%20Me")]
    [InlineData("?category=help%0A")]
    public async Task List_ShouldReturn400_WhenTheCategoryIsMissingOrInvalid(string query)
    {
        var (response, service) = await GetAsync(query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(service.Last);
    }

    private sealed class CategoryService : IContentPageService
    {
        public (string, string?, int, int)? Last { get; private set; }

        public Task<PagedResult<ContentCategoryEntry>> ListPublishedByCategoryAsync(
            string category, string? language, int page, int limit, CancellationToken ct = default)
        {
            Last = (category, language, page, limit);
            return Task.FromResult(new PagedResult<ContentCategoryEntry>
            {
                Items = [new ContentCategoryEntry("terms", "th", "Terms", null, 0)],
                Total = 11,
            });
        }

        public Task<ContentPage?> GetPublishedAsync(string slug, string? language, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ContentPage?> GetForEditAsync(string slug, string language, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<ContentPageSummary>> ListAsync(int page, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PagedResult<ContentPageRevision>> GetRevisionsAsync(string slug, string language, int page, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ContentSaveResult> SaveAsync(ContentPageSave save, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ContentSaveResult> RevertAsync(ContentPageRevert revert, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
