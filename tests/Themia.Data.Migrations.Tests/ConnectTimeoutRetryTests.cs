using System.Net;
using System.Net.Sockets;
using Themia.Data.Migrations.MySql;
using Themia.Data.Migrations.SqlServer;
using Xunit;

namespace Themia.Data.Migrations.Tests;

/// <summary>
/// A connect timeout while opening the lock connection has applied nothing, so it is retried on every engine. Uses the real driver
/// against a local listener that accepts and never answers: the exception shape the driver raises is what the retry decision depends on.
/// </summary>
public sealed class ConnectTimeoutRetryTests
{
    private const int Retries = 2;

    private sealed class SilentListener : IDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly List<TcpClient> accepted = [];
        private readonly Thread acceptLoop;

        public SilentListener()
        {
            listener.Start();
            acceptLoop = new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        var client = listener.AcceptTcpClient();
                        lock (accepted)
                        {
                            accepted.Add(client);
                        }
                    }
                }
                catch (SocketException)
                {
                }
                catch (ObjectDisposedException)
                {
                }
            })
            { IsBackground = true };
            acceptLoop.Start();
        }

        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

        public int Accepted
        {
            get
            {
                lock (accepted)
                {
                    return accepted.Count;
                }
            }
        }

        public void Dispose()
        {
            listener.Stop();
            lock (accepted)
            {
                accepted.ForEach(client => client.Dispose());
            }
        }
    }

    private static ThemiaMigrationOptions Options() => new()
    {
        LockConnectRetries = Retries,
        LockConnectBackoff = TimeSpan.Zero,
        Sleep = _ => { },
    };

    [Fact]
    public void RunExclusive_RetriesTheOpen_WhenSqlServerConnectTimesOut()
    {
        using var server = new SilentListener();
        var connectionString = $"Server=127.0.0.1,{server.Port};User Id=u;Password=p;Connect Timeout=1;ConnectRetryCount=0;Encrypt=false";

        var ex = Assert.Throws<MigrationLockException>(
            () => MigrationLock.RunExclusive(new SqlServerMigrationEngineAdapter(), connectionString, Options(), () => { }));

        Assert.Contains("could not open the connection", ex.Message);
        // The accept loop runs on its own thread, so give it a moment to count the last connection before asserting.
        SpinWait.SpinUntil(() => server.Accepted >= Retries + 1, TimeSpan.FromSeconds(5));
        Assert.Equal(Retries + 1, server.Accepted);
    }

    [Fact]
    public void RunExclusive_RetriesTheOpen_WhenMySqlConnectTimesOut()
    {
        using var server = new SilentListener();
        var connectionString = $"Server=127.0.0.1;Port={server.Port};User Id=u;Password=p;Connection Timeout=1";

        var ex = Assert.Throws<MigrationLockException>(
            () => MigrationLock.RunExclusive(new MySqlMigrationEngineAdapter(), connectionString, Options(), () => { }));

        Assert.Contains("could not open the connection", ex.Message);
        // The accept loop runs on its own thread, so give it a moment to count the last connection before asserting.
        SpinWait.SpinUntil(() => server.Accepted >= Retries + 1, TimeSpan.FromSeconds(5));
        Assert.Equal(Retries + 1, server.Accepted);
    }
}
