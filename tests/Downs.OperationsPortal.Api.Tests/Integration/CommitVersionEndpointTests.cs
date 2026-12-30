using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Downs.OperationsPortal.Api.CommitVersion;
using Downs.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Integration;

public sealed class CommitVersionEndpointTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory =
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            host.UseSetting("PortalOrigin", "http://localhost:5173")
        );

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task CommitVersion_WithoutSignIn_ReturnsCommit()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/commit-version",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(
            TestContext.Current.CancellationToken
        );
        Assert.Equal(
            GetCommitVersionHandler.FromInformationalVersion(GetInformationalVersion()),
            body?["commit"]
        );
    }

    [Fact]
    public async Task CommitVersion_LogsEntryAtDebug_AndNeverTheUrl()
    {
        using var logs = new CapturingLoggerProvider();
        using var factory = _factory.WithWebHostBuilder(host =>
            host.ConfigureLogging(logging => logging.AddProvider(logs))
        );
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/commit-version?marker=do-not-log",
            TestContext.Current.CancellationToken
        );

        Assert.Contains((LogLevel.Debug, "Getting commit version"), logs.Entries);
        Assert.Contains(logs.Entries, entry =>
            entry.Level == LogLevel.Debug
            && entry.Message == $"Returning commit version from {GetInformationalVersion()}"
        );
        Assert.DoesNotContain(logs.Entries, entry => entry.Message.Contains("do-not-log"));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task CommitVersion_WhenItFails_LogsTheExceptionAndReturnsNoDetails(
        string environment
    )
    {
        using var logs = new CapturingLoggerProvider();
        using var failingLogs = new FailingLoggerProvider("Getting commit version");
        using var factory = _factory.WithWebHostBuilder(host =>
            host.UseEnvironment(environment)
                .UseSetting("Logging:LogLevel:Default", "Debug")
                .ConfigureLogging(logging => logging.AddProvider(logs).AddProvider(failingLogs))
        );
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/commit-version",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("An error occurred while processing your request.", body);
        Assert.DoesNotContain("Simulated failure", body);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("   at ", body);

        var error = Assert.Single(logs.Entries, entry => entry.Level >= LogLevel.Error);
        Assert.StartsWith("Failed to read the commit this API was built from", error.Message);
        Assert.Contains("Simulated failure", error.Message);
        Assert.Contains("   at ", error.Message);
    }

    private static string? GetInformationalVersion() =>
        typeof(Program)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
}
