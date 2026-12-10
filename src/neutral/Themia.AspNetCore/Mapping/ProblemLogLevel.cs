using Microsoft.Extensions.Logging;
using Themia.AspNetCore.Exceptions;

namespace Themia.AspNetCore.Mapping;

/// <summary>The level an exception deserves in a log, following the status <c>ProblemDetailsMiddleware</c>
/// answers it with. For code that logs an exception before the middleware sees it, so a refusal the client
/// caused is not reported as a server error.</summary>
public static class ProblemLogLevel
{
    /// <summary>Gets <see cref="LogLevel.Warning"/> for an exception that maps to a status below 500, and
    /// <see cref="LogLevel.Error"/> for a 5xx, an unmapped exception, or a mapper that itself throws.</summary>
    /// <param name="exception">The exception about to be logged.</param>
    /// <param name="mappings">The registry filled by <c>AddThemiaProblemMapping</c>, if any.</param>
    /// <returns>The log level. A mapping registered for a base type applies to its subtypes.</returns>
    public static LogLevel For(Exception exception, ProblemMappingRegistry? mappings)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception switch
        {
            NotFoundException or ConflictException or ForbiddenException or UnauthorizedException
                or RateLimitException or ValidationException => LogLevel.Warning,
            ExternalServiceException => LogLevel.Error,
            _ => MappedStatus(exception, mappings) is < 500 ? LogLevel.Warning : LogLevel.Error,
        };
    }

    private static int? MappedStatus(Exception exception, ProblemMappingRegistry? mappings)
    {
        try
        {
            if (exception is IProblemMappable mappable) return mappable.ToProblemMapping().Status;
            return mappings is not null && mappings.TryMap(exception, out var mapping) ? mapping.Status : null;
        }
#pragma warning disable CA1031 // A failing mapper must not replace the exception being logged.
        catch (Exception)
        {
            return null;
        }
#pragma warning restore CA1031
    }
}
