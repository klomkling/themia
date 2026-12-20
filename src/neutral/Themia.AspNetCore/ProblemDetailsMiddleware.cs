using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Themia.AspNetCore.Exceptions;
using Themia.AspNetCore.Mapping;
using Themia.Logging.Abstractions;

namespace Themia.AspNetCore;

/// <summary>Catches <see cref="ThemiaException"/>s (and unhandled exceptions) and writes RFC-7807 responses.</summary>
public sealed class ProblemDetailsMiddleware(
    RequestDelegate next,
    ILogger<ProblemDetailsMiddleware> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Processes the request, translating thrown exceptions into problem responses.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client disconnected — cancellation flow, not a server error. Checked BEFORE the
            // response-started catch below so a client-abort OperationCanceledException is logged
            // consistently as cancellation (Debug) whether or not the response had started — never as an
            // error or a 500. The connection is gone, so don't write a response; log quietly and rethrow.
            logger.LogDebug("Request aborted by the client for {Method} {Path} (TraceId: {TraceId})",
                context.Request.Method, context.Request.Path, traceId);
            throw;
        }
#pragma warning disable THEMIA101 // Deliberate: response already started — cannot write problem details, must log here before rethrowing.
        catch (Exception ex) when (context.Response.HasStarted)
        {
            // The response is already on the wire; we cannot rewrite status/headers. Log and rethrow.
            logger.LogError(ForLog(context, ex), "Response already started; cannot write problem response for {Method} {Path} (TraceId: {TraceId})",
                context.Request.Method, context.Request.Path, traceId);
            throw;
        }
#pragma warning restore THEMIA101
        catch (NotFoundException ex) { await WriteAsync(context, 404, "Not Found", ex, traceId, LogLevel.Warning); }
        catch (ConflictException ex) { await WriteAsync(context, 409, "Conflict", ex, traceId, LogLevel.Warning); }
        catch (ForbiddenException ex) { await WriteAsync(context, 403, "Forbidden", ex, traceId, LogLevel.Warning); }
        catch (UnauthorizedException ex) { await WriteAsync(context, 401, "Unauthorized", ex, traceId, LogLevel.Warning); }
        catch (RateLimitException ex) { await WriteAsync(context, 429, "Too Many Requests", ex, traceId, LogLevel.Warning); }
        catch (ValidationException ex) { await WriteValidationAsync(context, ex, traceId); }
        catch (ExternalServiceException ex) { await WriteAsync(context, 503, "Service unavailable", ex, traceId, LogLevel.Error); }
        catch (Exception ex)
        {
            if (TryGetMapping(context, ex, out var mapping))
            {
                await WriteMappedAsync(context, ex, mapping, traceId);
            }
            else
            {
                logger.LogError(ForLog(context, ex), "Unhandled exception for {Method} {Path} (TraceId: {TraceId})",
                    context.Request.Method, context.Request.Path, traceId);
                await WriteGenericAsync(context, 500, "Server error", "An unexpected error occurred.", traceId);
            }
        }
    }

    // Exception messages and Data carry personal data, so the log gets a masked stand-in unless the app opts in.
    private static Exception ForLog(HttpContext ctx, Exception ex)
        => ctx.RequestServices?.GetService<IOptions<ExceptionLogDetailOptions>>()?.Value.IncludeExceptionDetail == true
            ? ex
            : MaskedException.From(ex);

    // Consumer-exception seam: an exception that implements IProblemMappable maps itself (no DI needed);
    // otherwise a registry registered via AddThemiaProblemMapping is consulted. RequestServices may be
    // null (e.g. unit tests constructing the middleware directly), so the lookup is null-safe.
    private static bool TryGetMapping(HttpContext ctx, Exception ex, out ProblemMapping mapping)
    {
        if (ex is IProblemMappable mappable) { mapping = mappable.ToProblemMapping(); return true; }
        var registry = ctx.RequestServices?.GetService<ProblemMappingRegistry>();
        if (registry is not null && registry.TryMap(ex, out mapping)) return true;
        mapping = null!;
        return false;
    }

    private async Task WriteMappedAsync(HttpContext ctx, Exception ex, ProblemMapping mapping, string traceId)
    {
        var status = mapping.Status;
        var level = status >= 500 ? LogLevel.Error : LogLevel.Warning;
        var title = ReasonPhrases.GetReasonPhrase(status);
        if (string.IsNullOrEmpty(title)) title = "Error";
        logger.Log(level, ForLog(ctx, ex), "Mapped consumer exception {Exception} -> {Status} for {Method} {Path} (TraceId: {TraceId})",
            ex.GetType().Name, status, ctx.Request.Method, ctx.Request.Path, traceId);

        ProblemDetails problem = mapping.ValidationPropertyName is { } prop
            ? new ValidationProblemDetails(new Dictionary<string, string[]> { [prop] = [ex.Message] })
            : new ProblemDetails();
        problem.Status = status;
        problem.Title = title;
        problem.Detail = ex.Message;
        problem.Instance = ctx.Request.Path;

        // Consumer metadata first, then reserved keys last so they can't be overridden.
        AddMetadata(problem, mapping.Metadata);
        problem.Extensions["traceId"] = traceId;
        if (mapping.ErrorCode is not null) problem.Extensions["errorCode"] = mapping.ErrorCode;
        if (mapping.RetryAfterSeconds is { } ra)
        {
            problem.Extensions["retryAfterSeconds"] = ra;
            ctx.Response.Headers.RetryAfter = ra.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        await WriteProblemAsync(ctx, problem, status, traceId);
    }

    private async Task WriteAsync(HttpContext ctx, int status, string title, ThemiaException ex, string traceId, LogLevel level)
    {
        logger.Log(level, ForLog(ctx, ex), "{Title} for {Method} {Path} (TraceId: {TraceId})",
            title, ctx.Request.Method, ctx.Request.Path, traceId);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = ex.Message,
            Instance = ctx.Request.Path,
        };
        // Consumer metadata first, then reserved keys last so they can't be overridden.
        AddMetadata(problem, ex.Metadata);
        problem.Extensions["traceId"] = traceId;
        if (ex.ErrorCode is not null) problem.Extensions["errorCode"] = ex.ErrorCode;
        if (ex is ExternalServiceException ese) problem.Extensions["service"] = ese.ServiceName;
        if (ex is RateLimitException rle)
        {
            problem.Extensions["retryAfterSeconds"] = rle.RetryAfterSeconds;
            ctx.Response.Headers.RetryAfter = rle.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        await WriteProblemAsync(ctx, problem, status, traceId);
    }

    private async Task WriteValidationAsync(HttpContext ctx, ValidationException ex, string traceId)
    {
        logger.LogWarning(ForLog(ctx, ex), "Validation error for {Method} {Path} (TraceId: {TraceId})",
            ctx.Request.Method, ctx.Request.Path, traceId);

        var problem = new ValidationProblemDetails(
            new Dictionary<string, string[]> { [ex.PropertyName] = [ex.Message] })
        {
            Status = 400,
            Title = "Validation error",
            Detail = ex.Message,
            Instance = ctx.Request.Path,
        };
        // Consumer metadata first, then reserved keys last so they can't be overridden.
        AddMetadata(problem, ex.Metadata);
        problem.Extensions["traceId"] = traceId;
        if (ex.ErrorCode is not null) problem.Extensions["errorCode"] = ex.ErrorCode;

        await WriteProblemAsync(ctx, problem, 400, traceId);
    }

    private async Task WriteGenericAsync(HttpContext ctx, int status, string title, string detail, string traceId)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = ctx.Request.Path,
            Extensions = { ["traceId"] = traceId },
        };
        await WriteProblemAsync(ctx, problem, status, traceId);
    }

    // Serializes the body BEFORE touching the response. Consumer-supplied Metadata values are
    // arbitrary objects, so serialization can fail; if it does, we drop the extensions and emit a
    // minimal, guaranteed-serializable body rather than letting the throw escape this error handler.
    private async Task WriteProblemAsync(HttpContext ctx, ProblemDetails problem, int status, string traceId)
    {
        string payload;
        try
        {
            payload = JsonSerializer.Serialize(problem, problem.GetType(), Json);
        }
        catch (Exception serEx)
        {
            logger.LogError(ForLog(ctx, serEx), "Failed to serialize problem response for {Method} {Path} (TraceId: {TraceId}); dropping extensions",
                ctx.Request.Method, ctx.Request.Path, traceId);
            problem.Extensions.Clear();
            problem.Extensions["traceId"] = traceId;
            payload = JsonSerializer.Serialize(problem, problem.GetType(), Json);
        }

        ResetResponse(ctx, status);
        await ctx.Response.WriteAsync(payload);
    }

    // Clears any Content-Length a downstream component may have set before throwing
    // (a stale value would truncate the problem body) and sets the problem content type/status.
    private static void ResetResponse(HttpContext ctx, int status)
    {
        ctx.Response.ContentLength = null;
        ctx.Response.ContentType = "application/problem+json";
        ctx.Response.StatusCode = status;
    }

    private static void AddMetadata(ProblemDetails problem, IReadOnlyDictionary<string, object?>? metadata)
    {
        if (metadata is null) return;
        foreach (var pair in metadata)
            problem.Extensions[pair.Key] = pair.Value;
    }
}
