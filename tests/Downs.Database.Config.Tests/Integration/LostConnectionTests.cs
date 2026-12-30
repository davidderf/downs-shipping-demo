using System.Net;
using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Xunit;

namespace Downs.Database.Config.Tests.Integration;

/// <summary>
/// Uses real connections, because Windows and Linux report the same failure with different numbers.
/// </summary>
public sealed class LostConnectionTests
{
    [Fact]
    public async Task CanWaitingFix_ConnectionRefused_IsTrue()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await AssertWaitingCanFixAsync(port);
    }

    [Fact]
    public async Task CanWaitingFix_ConnectionDroppedDuringSignIn_IsTrue()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var dropConnection = Task.Run(
            async () =>
            {
                using var client = await listener.AcceptTcpClientAsync(cancellationToken);
                await client.GetStream().ReadExactlyAsync(new byte[1], cancellationToken);
            },
            cancellationToken
        );

        await AssertWaitingCanFixAsync(((IPEndPoint)listener.LocalEndpoint).Port);
        await dropConnection;
    }

    private static async Task AssertWaitingCanFixAsync(int port)
    {
        await using var connection = new SqlConnection(
            new SqlConnectionStringBuilder
            {
                DataSource = $"127.0.0.1,{port}",
                Encrypt = SqlConnectionEncryptOption.Mandatory,
                ConnectTimeout = 5,
                ConnectRetryCount = 0,
                Pooling = false,
            }.ConnectionString
        );

        var exception = await Assert.ThrowsAsync<SqlException>(() =>
            connection.OpenAsync(TestContext.Current.CancellationToken)
        );

        Assert.True(
            DatabaseWaiter.CanWaitingFix(exception.Number),
            $"SQL error {exception.Number} isn't retried"
        );
    }
}
