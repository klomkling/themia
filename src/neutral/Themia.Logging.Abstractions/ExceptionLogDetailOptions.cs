namespace Themia.Logging.Abstractions;

/// <summary>Controls how much of a failed request's exception Themia's own logging writes.</summary>
public sealed class ExceptionLogDetailOptions
{
    /// <summary>
    /// Log the original exception, message and <see cref="Exception.Data"/> included. Off by default, because
    /// those routinely carry personal data: the log then gets a <see cref="MaskedException"/> instead.
    /// The same switch restores the raw cache key in the caching behaviour and the raw blob key in tenant storage.
    /// </summary>
    public bool IncludeExceptionDetail { get; set; }
}
