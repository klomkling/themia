using System.Net;
using System.Text;
using Xunit;

namespace Themia.Content.AspNetCore.Tests;

public class ContentEffectiveDateEndpointTests
{
    private const string Prefix = "/api/v1/admin/content";
    private const string Base = "\"title\":\"T\",\"markdown\":\"# T\",\"isPublished\":true,\"expectedVersion\":1";

    private static async Task<(HttpStatusCode Status, ContentPageSave? Save)> PutAsync(string json)
    {
        var service = new FakeContentPageService();
        var options = new ContentAdminOptions { Authorize = _ => Task.FromResult(true) };
        var client = await ContentTestServer.StartAsync(service, e => e.MapThemiaContentAdminEndpoints(options, Prefix));
        using var request = new HttpRequestMessage(HttpMethod.Put, Prefix + "/pages/terms/th")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(ContentTestServer.UserHeader, "user-7");
        var response = await client.SendAsync(request);
        return (response.StatusCode, service.LastSave);
    }

    [Fact]
    public async Task Put_ShouldKeepTheStoredDate_WhenTheBodyOmitsIt()
    {
        var (_, save) = await PutAsync("{" + Base + "}");

        Assert.Null(save!.EffectiveDate);
    }

    [Fact]
    public async Task Put_ShouldClearTheDate_WhenTheBodySendsNull()
    {
        var (_, save) = await PutAsync("{" + Base + ",\"effectiveDate\":null}");

        Assert.Equal(ContentDateChange.Clear, save!.EffectiveDate);
    }

    [Fact]
    public async Task Put_ShouldSetTheDate_WhenTheBodySendsOne()
    {
        var (_, save) = await PutAsync("{" + Base + ",\"effectiveDate\":\"2026-09-12\"}");

        Assert.Equal(ContentDateChange.Set(new DateOnly(2026, 9, 12)), save!.EffectiveDate);
    }

    [Theory]
    [InlineData("\"12/09/2026\"")]
    [InlineData("\"2026-9-12\"")]
    [InlineData("\"2026-02-30\"")]
    [InlineData("\"\"")]
    [InlineData("20260912")]
    public async Task Put_ShouldRefuseTheBody_WhenTheDateIsNotAnIsoDate(string value)
    {
        var (status, save) = await PutAsync("{" + Base + ",\"effectiveDate\":" + value + "}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Null(save);
    }

    [Theory]
    [InlineData("2026-09-12", "\"effectiveDate\":\"2026-09-12\"")]
    [InlineData(null, "\"effectiveDate\":null")]
    public async Task PublicRead_ShouldCarryTheDate(string? date, string expected)
    {
        var service = new FakeContentPageService
        {
            Page = FakeContentPageService.SamplePage() with
            {
                EffectiveDate = date is null ? null : DateOnly.ParseExact(date, "yyyy-MM-dd"),
            },
        };
        var client = await ContentTestServer.StartAsync(service, e => e.MapThemiaContentPublicEndpoints("/pages"));

        var json = await client.GetStringAsync("/pages/terms");

        Assert.Contains(expected, json, StringComparison.Ordinal);
    }
}
