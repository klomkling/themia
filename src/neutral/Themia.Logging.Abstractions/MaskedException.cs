namespace Themia.Logging.Abstractions;

/// <summary>
/// Stands in for an exception in a log: the original type name and stack trace, and no message or
/// <see cref="Exception.Data"/>. Inner exceptions are masked the same way.
/// </summary>
public sealed class MaskedException : Exception
{
    // Bounds a pathological or self-referencing inner chain.
    private const int MaxDepth = 10;

    private readonly string? _stackTrace;

    private MaskedException(string originalTypeName, string? stackTrace, MaskedException? inner)
        : base($"{originalTypeName} (message masked)", inner)
    {
        OriginalTypeName = originalTypeName;
        _stackTrace = stackTrace;
    }

    /// <summary>Full type name of the masked exception.</summary>
    public string OriginalTypeName { get; }

    /// <inheritdoc />
    public override string? StackTrace => _stackTrace;

    /// <summary>Masks <paramref name="exception"/> and its inner exceptions.</summary>
    public static MaskedException From(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return From(exception, MaxDepth);
    }

    private static MaskedException From(Exception exception, int depth) => new(
        exception.GetType().FullName ?? exception.GetType().Name,
        exception.StackTrace,
        exception.InnerException is { } inner && depth > 1 ? From(inner, depth - 1) : null);
}
