using System.Data.Common;
using Microsoft.Data.Sqlite;
using Themia.Exceptional.Alerts;
using Xunit;

namespace Themia.Exceptional.Tests;

public sealed class DapperExceptionAlertStoreDeadlockRetryTests
{
    private const string NoOpSql = "SELECT 1";
    private const int MaxRetries = 3;

    [Fact]
    public async Task Write_IsRetriedAndSucceeds_WhenTheFirstAttemptIsADeadlockVictim()
    {
        var dialect = new FailingDialect(failures: 1, () => new FakeDeadlockException());

        await new DapperExceptionAlertStore(dialect).MarkSentAsync(Guid.NewGuid(), default);

        Assert.Equal(2, dialect.Attempts);
    }

    [Fact]
    public async Task Write_IsRethrownAfterFourAttempts_WhenEveryAttemptIsADeadlockVictim()
    {
        var dialect = new FailingDialect(failures: int.MaxValue, () => new FakeDeadlockException());

        await Assert.ThrowsAsync<FakeDeadlockException>(
            () => new DapperExceptionAlertStore(dialect).MarkSentAsync(Guid.NewGuid(), default));

        Assert.Equal(MaxRetries + 1, dialect.Attempts);
    }

    [Fact]
    public async Task Write_IsNotRetried_WhenTheFailureIsNotADeadlock()
    {
        var dialect = new FailingDialect(failures: int.MaxValue, () => new FakeOtherException());

        await Assert.ThrowsAsync<FakeOtherException>(
            () => new DapperExceptionAlertStore(dialect).MarkSentAsync(Guid.NewGuid(), default));

        Assert.Equal(1, dialect.Attempts);
    }

    [Fact]
    public async Task Write_StopsRetrying_WhenCancelledDuringTheBackoff()
    {
        using var cancellation = new CancellationTokenSource();
        var dialect = new FailingDialect(failures: int.MaxValue, () =>
        {
            cancellation.Cancel();
            return new FakeDeadlockException();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new DapperExceptionAlertStore(dialect).MarkSentAsync(Guid.NewGuid(), cancellation.Token));

        Assert.Equal(1, dialect.Attempts);
    }

    private sealed class FakeDeadlockException : DbException;

    private sealed class FakeOtherException : DbException;

    /// <summary>Fails the first <c>failures</c> connection attempts with the supplied exception, then hands out SQLite.</summary>
    private sealed class FailingDialect(int failures, Func<DbException> failure) : IExceptionAlertSqlDialect
    {
        public int Attempts { get; private set; }

        public DbConnection CreateConnection()
        {
            Attempts++;
            if (Attempts <= failures)
                throw failure();
            return new SqliteConnection("Data Source=:memory:");
        }

        public bool IsDuplicateClaim(Exception exception) => false;

        public bool IsDeadlock(Exception exception) => exception is FakeDeadlockException;

        public string CandidatesSql => NoOpSql;
        public string ClaimSql => NoOpSql;
        public string ClaimedRowsSql => NoOpSql;
        public string StaleBatchSql => NoOpSql;
        public string ReclaimSql => NoOpSql;
        public string FailExhaustedSql => NoOpSql;
        public string MarkSentSql => NoOpSql;
        public string MarkFailedSql => NoOpSql;
        public string SentBatchesLastHourSql => NoOpSql;
        public string CleanupSql => NoOpSql;
    }
}
