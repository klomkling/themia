using Microsoft.Extensions.Logging;
using Themia.Logging.Abstractions;

namespace Themia.AspNetCore.Mapping;

internal sealed class ProblemExceptionLogLevel(ProblemMappingRegistry mappings) : IExceptionLogLevel
{
    public LogLevel For(Exception exception) => ProblemLogLevel.For(exception, mappings);
}
