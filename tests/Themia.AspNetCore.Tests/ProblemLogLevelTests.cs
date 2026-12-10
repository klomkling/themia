using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Themia.AspNetCore.Exceptions;
using Themia.AspNetCore.Mapping;
using Themia.TestSupport;
using Xunit;

namespace Themia.AspNetCore.Tests;

public sealed class ProblemLogLevelTests
{
    private sealed class MappableException(int status) : Exception("mapped"), IProblemMappable
    {
        public ProblemMapping ToProblemMapping() => new(status);
    }

    private sealed class ThrowingMappableException : Exception, IProblemMappable
    {
        public ProblemMapping ToProblemMapping() => throw new InvalidOperationException("mapper bug");
    }

    private static ProblemMappingRegistry Registry()
    {
        var registry = new ProblemMappingRegistry();
        registry.Register<ArgumentException>(_ => new ProblemMapping(400));
        registry.Register<TimeoutException>(_ => new ProblemMapping(504));
        return registry;
    }

    public static TheoryData<Exception, LogLevel> Cases() => new()
    {
        { new NotFoundException("x"), LogLevel.Warning },
        { new ConflictException("x"), LogLevel.Warning },
        { new ForbiddenException("x"), LogLevel.Warning },
        { new UnauthorizedException("x"), LogLevel.Warning },
        { new RateLimitException("x", 1), LogLevel.Warning },
        { new ValidationException("name", "x"), LogLevel.Warning },
        { new ExternalServiceException("svc", "x"), LogLevel.Error },
        { new MappableException(402), LogLevel.Warning },
        { new MappableException(502), LogLevel.Error },
        { new ArgumentException("x"), LogLevel.Warning },
        // A mapping on a broad base type covers its subtypes, bug-shaped ones included.
        { new ArgumentOutOfRangeException("x"), LogLevel.Warning },
        { new TimeoutException(), LogLevel.Error },
        { new InvalidOperationException("x"), LogLevel.Error },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void For_returns_the_level_of_the_mapped_status(Exception exception, LogLevel expected) =>
        Assert.Equal(expected, ProblemLogLevel.For(exception, Registry()));

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task For_matches_the_level_the_middleware_logs(Exception exception, LogLevel expected)
    {
        var services = new ServiceCollection().AddSingleton(Registry()).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        var logger = new RecordingLogger<ProblemDetailsMiddleware>();

        await new ProblemDetailsMiddleware(_ => throw exception, logger).InvokeAsync(context);

        Assert.Equal(expected, Assert.Single(logger.Entries).Level);
    }

    [Fact]
    public void For_is_error_for_an_unregistered_exception_without_a_registry() =>
        Assert.Equal(LogLevel.Error, ProblemLogLevel.For(new ArgumentException("x"), mappings: null));

    [Fact]
    public void For_is_error_when_the_mapper_throws() =>
        Assert.Equal(LogLevel.Error, ProblemLogLevel.For(new ThrowingMappableException(), mappings: null));
}
