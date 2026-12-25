using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Integration;

public sealed class GreetingEndpointTests : IDisposable
{
    private const string PortalOrigin = "http://localhost:5173";
    private const string AllowedOriginHeader = "Access-Control-Allow-Origin";

    private readonly WebApplicationFactory<Program> _factory = CreateFactory(PortalOrigin);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Greeting_WithoutSignIn_ReturnsGreeting()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/greeting",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(
            TestContext.Current.CancellationToken
        );
        Assert.Equal("Hello from the DOWNS API", body?["message"]);
    }

    [Fact]
    public async Task Greeting_FromPortalOrigin_IsAllowed()
    {
        using var response = await GetGreetingFromOriginAsync(_factory, PortalOrigin);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues(AllowedOriginHeader, out var allowedOrigins));
        Assert.Equal("http://localhost:5173", Assert.Single(allowedOrigins));
    }

    [Fact]
    public async Task Greeting_WhenPortalOriginSettingEndsWithSlash_AllowsPortalOrigin()
    {
        using var factory = CreateFactory(portalOrigin: "http://localhost:5173/");

        using var response = await GetGreetingFromOriginAsync(factory, "http://localhost:5173");

        Assert.True(response.Headers.TryGetValues(AllowedOriginHeader, out var allowedOrigins));
        Assert.Equal("http://localhost:5173", Assert.Single(allowedOrigins));
    }

    [Fact]
    public async Task Greeting_FromOtherOrigin_IsNotAllowed()
    {
        using var response = await GetGreetingFromOriginAsync(
            _factory,
            "https://other.example.com"
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains(AllowedOriginHeader));
    }

    [Theory]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("https://*")]
    [InlineData("localhost:5173")]
    public void Startup_WithoutWebAddressAsPortalOrigin_Fails(string portalOrigin)
    {
        using var factory = CreateFactory(portalOrigin);

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("PortalOrigin", exception.Message);
    }

    [Fact]
    public async Task Greeting_LogsEntryAtDebug_AndNeverTheUrl()
    {
        using var logs = new CapturingLoggerProvider();
        using var factory = _factory.WithWebHostBuilder(host =>
            host.ConfigureLogging(logging => logging.AddProvider(logs))
        );
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/greeting?marker=do-not-log",
            TestContext.Current.CancellationToken
        );

        Assert.Contains((LogLevel.Debug, "Getting greeting"), logs.Entries);
        Assert.DoesNotContain(logs.Entries, entry => entry.Message.Contains("do-not-log"));
    }

    [Fact]
    public async Task Greeting_AtInformationLevelInProduction_NeverLogsTheUrl()
    {
        using var logs = new CapturingLoggerProvider();
        using var factory = _factory.WithWebHostBuilder(host =>
            host.UseEnvironment("Production")
                .UseSetting("Logging:LogLevel:Default", "Information")
                .ConfigureLogging(logging => logging.AddProvider(logs))
        );
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/greeting?marker=do-not-log",
            TestContext.Current.CancellationToken
        );

        Assert.Contains(logs.Entries, entry => entry.Level == LogLevel.Information);
        Assert.DoesNotContain(logs.Entries, entry => entry.Message.Contains("do-not-log"));
    }

    private static WebApplicationFactory<Program> CreateFactory(string portalOrigin) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            host.UseSetting("PortalOrigin", portalOrigin)
        );

    private static async Task<HttpResponseMessage> GetGreetingFromOriginAsync(
        WebApplicationFactory<Program> factory,
        string origin
    )
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/greeting");
        request.Headers.Add("Origin", origin);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Entries.Enqueue((logLevel, formatter(state, exception)));

        public void Dispose() { }
    }
}
