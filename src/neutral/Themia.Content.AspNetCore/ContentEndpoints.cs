using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Themia.Content.AspNetCore;

/// <summary>Maps Themia.Content's HTTP endpoints. A consumer that keeps its own controllers maps neither.</summary>
public static class ContentEndpoints
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;
    private const string LoggerCategory = "Themia.Content.AspNetCore";

    /// <summary>Maps <c>GET {prefix}/{slug}?lang=</c>: the published page in the requested language, else the fallback
    /// language, else 404. No authorization, so the body is a <see cref="PublicContentPage"/>: no editor id, no publish flag. Caching is the consumer's decision.
    /// Also maps <c>GET {prefix}?category=&amp;lang=&amp;page=&amp;limit=</c>: the published pages of one category;
    /// 400 when <c>category</c> is missing or invalid.</summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="prefix">The route prefix, including any API version segment (for example <c>/api/v1/pages</c>).</param>
    /// <returns>The route group, for further configuration.</returns>
    public static RouteGroupBuilder MapThemiaContentPublicEndpoints(this IEndpointRouteBuilder endpoints, string prefix = "/pages")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);

        var group = endpoints.MapGroup(prefix);
        group.MapGet("", async (
            string? category, string? lang, string? page, string? limit, IContentPageService service, CancellationToken ct) =>
            ContentCategories.IsValid(category)
                ? await PagedAsync(page, limit, (p, l) => service.ListPublishedByCategoryAsync(category!, lang, p, l, ct))
                    .ConfigureAwait(false)
                : ContentHttpResults.InvalidCategory());

        group.MapGet("{slug}", async (string slug, string? lang, IContentPageService service, CancellationToken ct) =>
        {
            var page = await service.GetPublishedAsync(slug, lang, ct).ConfigureAwait(false);
            return page is null ? ContentHttpResults.NotFound() : ContentHttpResults.Data(PublicContentPage.From(page));
        });
        return group;
    }

    /// <summary>
    /// Maps the admin routes under <paramref name="prefix"/>: <c>GET pages</c>, <c>GET pages/{slug}/{language}</c>,
    /// <c>PUT pages/{slug}/{language}</c>, <c>GET pages/{slug}/{language}/revisions</c> and
    /// <c>POST pages/{slug}/{language}/revert</c>.
    /// </summary>
    /// <remarks>Every route runs <see cref="ContentAdminOptions.Authorize"/> first and is refused — 401 when the request is
    /// unauthenticated, 403 otherwise — when it is unset, returns <see langword="false"/> or throws.</remarks>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="options">Authorization and editor resolution.</param>
    /// <param name="prefix">The route prefix, including any API version segment.</param>
    /// <returns>The route group, for further configuration.</returns>
    public static RouteGroupBuilder MapThemiaContentAdminEndpoints(
        this IEndpointRouteBuilder endpoints, ContentAdminOptions options, string prefix = "/admin/content")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);

        var logger = endpoints.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger(LoggerCategory);
        if (options.Authorize is null)
        {
            logger?.LogWarning(
                "Content admin endpoints mounted at {Prefix} without an Authorize delegate; every request is refused.", prefix);
        }

        var group = endpoints.MapGroup(prefix);
        group.AddEndpointFilter((context, next) => AuthorizeAsync(context, next, options, logger));

        group.MapGet("pages", async (string? page, string? limit, IContentPageService service, CancellationToken ct) =>
            await PagedAsync(page, limit, (p, l) => service.ListAsync(p, l, ct)).ConfigureAwait(false));

        group.MapGet("pages/{slug}/{language}", async (string slug, string language, IContentPageService service, CancellationToken ct) =>
        {
            var found = await service.GetForEditAsync(slug, language, ct).ConfigureAwait(false);
            return found is null ? ContentHttpResults.NotFound() : ContentHttpResults.Data(found);
        });

        group.MapPut("pages/{slug}/{language}", async (
            string slug, string language, HttpContext http, IContentPageService service,
            IOptions<JsonOptions> jsonOptions, CancellationToken ct) =>
        {
            var (body, error) = await ReadJsonBodyAsync<SavePageRequest>(http.Request, jsonOptions.Value.SerializerOptions, ct)
                .ConfigureAwait(false);
            if (error is not null)
            {
                return error;
            }

            if (!TryReadDateChange(body!.EffectiveDate, out var effectiveDate))
            {
                return ContentHttpResults.Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["effectiveDate"] = ["Effective date must be a date written yyyy-MM-dd, or null."],
                });
            }

            return ContentHttpResults.FromSave(await service.SaveAsync(
                new ContentPageSave(slug, language, body!.Title, body.Markdown, body.IsPublished, body.ExpectedVersion,
                    body.ChangeSummary, options.ResolveEditorId(http))
                {
                    Category = body.Category,
                    Summary = body.Summary,
                    SortOrder = body.SortOrder,
                    EffectiveDate = effectiveDate,
                },
                ct).ConfigureAwait(false));
        });

        group.MapGet("pages/{slug}/{language}/revisions", async (
            string slug, string language, string? page, string? limit, IContentPageService service, CancellationToken ct) =>
            await PagedAsync(page, limit, (p, l) => service.GetRevisionsAsync(slug, language, p, l, ct)).ConfigureAwait(false));

        group.MapPost("pages/{slug}/{language}/revert", async (
            string slug, string language, HttpContext http, IContentPageService service,
            IOptions<JsonOptions> jsonOptions, CancellationToken ct) =>
        {
            var (body, error) = await ReadJsonBodyAsync<RevertPageRequest>(http.Request, jsonOptions.Value.SerializerOptions, ct)
                .ConfigureAwait(false);
            if (error is not null)
            {
                return error;
            }

            return ContentHttpResults.FromSave(await service.RevertAsync(
                new ContentPageRevert(slug, language, body!.Version, body.ExpectedVersion, body.ChangeSummary, options.ResolveEditorId(http)),
                ct).ConfigureAwait(false));
        });

        return group;
    }

    /// <summary>Reads and validates a JSON request body. Runs inside the handler — after the group's authorization
    /// filter — so a malformed or disallowed body from an unauthorized caller never reaches this code.</summary>
    private static bool TryReadDateChange(JsonElement value, out ContentDateChange? change)
    {
        change = value.ValueKind == JsonValueKind.Null ? ContentDateChange.Clear : null;
        if (value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.String || !DateOnly.TryParseExact(
            value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return false;
        }

        change = ContentDateChange.Set(date);
        return true;
    }

    private static async Task<(T? Value, IResult? Error)> ReadJsonBodyAsync<T>(
        HttpRequest request, JsonSerializerOptions serializerOptions, CancellationToken ct)
        where T : class
    {
        if (!request.HasJsonContentType())
        {
            return (null, ContentHttpResults.UnsupportedMediaType());
        }

        T? value;
        try
        {
            value = await request.ReadFromJsonAsync<T>(serializerOptions, ct).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // InvalidOperationException also covers an unrecognised charset (e.g. "charset=bogus"), which
            // System.Text.Json's body reader throws before it can even attempt to parse JSON.
            return (null, ContentHttpResults.InvalidBody());
        }

        return value is null ? (null, ContentHttpResults.InvalidBody()) : (value, null);
    }

    private static async ValueTask<object?> AuthorizeAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next, ContentAdminOptions options, ILogger? logger)
    {
        var http = context.HttpContext;
        bool allowed;
        try
        {
            allowed = options.Authorize is not null && await options.Authorize(http).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !http.RequestAborted.IsCancellationRequested)
        {
            // A broken delegate must not open the routes. Logged once here; the request is refused below.
            // An OperationCanceledException from an actually-aborted request is not "broken" — let it propagate.
            logger?.LogWarning(exception, "Content admin Authorize delegate threw; the request is refused.");
            allowed = false;
        }

        if (allowed)
        {
            return await next(context).ConfigureAwait(false);
        }

        return http.User.Identity?.IsAuthenticated == true ? ContentHttpResults.Forbidden() : ContentHttpResults.Unauthorized();
    }

    private static async Task<IResult> PagedAsync<T>(string? page, string? limit, Func<int, int, Task<PagedResult<T>>> query)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var maxPage = int.MaxValue / MaxPageSize;
        var p = 1;
        var l = DefaultPageSize;

        if (page is not null && !int.TryParse(page, NumberStyles.Integer, CultureInfo.InvariantCulture, out p))
        {
            errors["page"] = ["Page must be a whole number."];
        }
        else if (p < 1 || p > maxPage)
        {
            errors["page"] = [$"Page must be between 1 and {maxPage}."];
        }

        if (limit is not null && !int.TryParse(limit, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
        {
            errors["limit"] = ["Limit must be a whole number."];
        }
        else if (l < 1 || l > MaxPageSize)
        {
            errors["limit"] = [$"Limit must be between 1 and {MaxPageSize}."];
        }

        if (errors.Count > 0)
        {
            return ContentHttpResults.Invalid(errors);
        }

        return ContentHttpResults.List(await query(p, l).ConfigureAwait(false), p, l);
    }
}
