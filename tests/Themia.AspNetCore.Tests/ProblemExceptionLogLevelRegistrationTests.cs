using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Themia.AspNetCore.Mapping;
using Themia.Logging.Abstractions;
using Xunit;

namespace Themia.AspNetCore.Tests;

public sealed class ProblemExceptionLogLevelRegistrationTests
{
    private sealed class PlanLimitException : Exception;

    private sealed class SeatLimitException : Exception;

    private sealed class AlwaysCritical : IExceptionLogLevel
    {
        public LogLevel For(Exception exception) => LogLevel.Critical;
    }

    [Fact]
    public void AddThemiaProblemMapping_registers_one_log_level_that_sees_every_mapping()
    {
        var services = new ServiceCollection();
        services.AddThemiaProblemMapping<PlanLimitException>(_ => new ProblemMapping(402));
        services.AddThemiaProblemMapping<SeatLimitException>(_ => new ProblemMapping(503));

        var levels = Assert.Single(services.BuildServiceProvider().GetServices<IExceptionLogLevel>());

        Assert.Equal(LogLevel.Warning, levels.For(new PlanLimitException()));
        Assert.Equal(LogLevel.Error, levels.For(new SeatLimitException()));
    }

    [Fact]
    public void AddThemiaProblemMapping_keeps_a_log_level_the_app_registered_first()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IExceptionLogLevel, AlwaysCritical>();
        services.AddThemiaProblemMapping<PlanLimitException>(_ => new ProblemMapping(402));

        var levels = services.BuildServiceProvider().GetRequiredService<IExceptionLogLevel>();

        Assert.IsType<AlwaysCritical>(levels);
    }
}
