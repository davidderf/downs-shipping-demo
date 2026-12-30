using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.Database.Config.Tests.Unit;

public sealed class DatabaseWaiterTests
{
    private readonly InstantTimeProvider _time = new();
    private readonly CapturingLogger<DatabaseWaiter> _logger = new();

    [Theory]
    [InlineData(40613)]
    [InlineData(40615)]
    [InlineData(40197)]
    [InlineData(40501)]
    [InlineData(49918)]
    [InlineData(49919)]
    [InlineData(49920)]
    [InlineData(10053)]
    [InlineData(10054)]
    [InlineData(10060)]
    [InlineData(11001)]
    [InlineData(258)]
    [InlineData(1225)]
    [InlineData(0)]
    [InlineData(-2)]
    public void CanWaitingFix_TemporaryError_IsTrue(int sqlErrorNumber) =>
        Assert.True(DatabaseWaiter.CanWaitingFix(sqlErrorNumber));

    [Theory]
    [InlineData(18456)]
    [InlineData(4060)]
    public void CanWaitingFix_PermanentError_IsFalse(int sqlErrorNumber) =>
        Assert.False(DatabaseWaiter.CanWaitingFix(sqlErrorNumber));

    [Fact]
    public async Task Wait_DatabaseWakesUp_KeepsTryingEveryTenSeconds()
    {
        var start = _time.GetUtcNow();
        var attemptTimes = new List<TimeSpan>();

        await WaitAsync(() =>
        {
            attemptTimes.Add(_time.GetUtcNow() - start);
            if (attemptTimes.Count < 3)
            {
                throw new FakeSqlException(40613);
            }
        });

        Assert.Equal(
            [TimeSpan.Zero, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20)],
            attemptTimes
        );
    }

    [Theory]
    [InlineData(18456)]
    [InlineData(null)]
    public async Task Wait_ErrorThatWaitingCannotFix_FailsAtOnce(int? sqlErrorNumber)
    {
        var attempts = 0;
        var error = new FakeSqlException(sqlErrorNumber);

        var thrown = await Assert.ThrowsAsync<FakeSqlException>(() =>
            WaitAsync(() =>
            {
                attempts++;
                throw error;
            })
        );

        Assert.Same(error, thrown);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task Wait_DatabaseNeverWakes_GivesUpAfterTenMinutes()
    {
        var start = _time.GetUtcNow();
        var lastAttempt = TimeSpan.Zero;

        await Assert.ThrowsAsync<FakeSqlException>(() =>
            WaitAsync(() =>
            {
                lastAttempt = _time.GetUtcNow() - start;
                throw new FakeSqlException(40613);
            })
        );

        Assert.Equal(TimeSpan.FromMinutes(10), lastAttempt);
        Assert.Equal(TimeSpan.FromMinutes(10), _time.GetUtcNow() - start);
    }

    [Fact]
    public async Task Wait_Retry_LogsTheErrorWithoutItsMessage()
    {
        var attempts = 0;

        await WaitAsync(() =>
        {
            attempts++;
            if (attempts == 1)
            {
                throw new FakeSqlException(40613);
            }
        });

        var (level, message) = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, level);
        Assert.Contains("FakeSqlException", message);
        Assert.Contains("40613", message);
        Assert.Contains("DatabaseWaiterTests.cs:", message);
        Assert.DoesNotContain("pat@example.com", message);
    }

    private Task WaitAsync(Action connect) =>
        new DatabaseWaiter(_time, _logger, exception =>
            (exception as FakeSqlException)?.SqlErrorNumber
        ).WaitAsync(
            _ =>
            {
                connect();
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken
        );

    // SqlException has no public constructor
    private sealed class FakeSqlException(int? sqlErrorNumber)
        : Exception("Server for pat@example.com isn't available")
    {
        public int? SqlErrorNumber { get; } = sqlErrorNumber;
    }
}
