using Quartz;

namespace Themia.Modules.Scheduling.IntegrationTests;

[DisallowConcurrentExecution]
public sealed class NoOpJob : IJob
{
    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
        => ValueTask.CompletedTask;
}
