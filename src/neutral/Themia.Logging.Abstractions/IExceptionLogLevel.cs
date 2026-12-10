using Microsoft.Extensions.Logging;

namespace Themia.Logging.Abstractions;

/// <summary>Decides the level an exception deserves in a log. Code that logs an exception before the
/// application's error handling sees it asks this, and logs <see cref="LogLevel.Error"/> when none is
/// registered.</summary>
public interface IExceptionLogLevel
{
    /// <summary>Gets the level to log <paramref name="exception"/> at.</summary>
    /// <param name="exception">The exception about to be logged.</param>
    /// <returns>The log level.</returns>
    LogLevel For(Exception exception);
}
