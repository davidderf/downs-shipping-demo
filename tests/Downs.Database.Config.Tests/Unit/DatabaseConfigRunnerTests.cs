using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.Database.Config.Tests.Unit;

public sealed class DatabaseConfigRunnerTests
{
    private readonly CapturingLogger<DatabaseConfigRunner> _logger = new();
    private readonly List<string> _finishedSteps = [];

    [Fact]
    public async Task Run_AllStepsSucceed_RunsThemInOrderAndReturnsZero()
    {
        var exitCode = await RunAsync(Succeed("first"), Succeed("second"), Succeed("third"));

        Assert.Equal(0, exitCode);
        Assert.Equal(["first", "second", "third"], _finishedSteps);
    }

    [Fact]
    public async Task Run_StepFails_StopsAndReturnsOne()
    {
        var exitCode = await RunAsync(Succeed("first"), Fail("second"), Succeed("third"));

        Assert.Equal(1, exitCode);
        Assert.Equal(["first"], _finishedSteps);
    }

    [Fact]
    public async Task Run_StepFails_LogsTheErrorWithoutAnyMessage()
    {
        await RunAsync(Fail("Example step"));

        var (_, message) = Assert.Single(_logger.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Contains("Example step", message);
        Assert.Contains("InvalidOperationException", message);
        Assert.Contains("TimeoutException", message);
        Assert.Contains("DatabaseConfigRunnerTests.cs:", message);
        Assert.All(_logger.Entries, entry =>
            Assert.DoesNotContain("pat@example.com", entry.Message)
        );
    }

    private Task<int> RunAsync(params ConfigStep[] steps) =>
        new DatabaseConfigRunner(_logger).RunAsync(steps, TestContext.Current.CancellationToken);

    private ConfigStep Succeed(string name) => new(name, _ =>
        {
            _finishedSteps.Add(name);
            return Task.CompletedTask;
        });

    private static ConfigStep Fail(string name) =>
        new(name, _ =>
            throw new InvalidOperationException(
                "Failed for pat@example.com",
                new TimeoutException("No answer from pat@example.com")
            )
        );
}
