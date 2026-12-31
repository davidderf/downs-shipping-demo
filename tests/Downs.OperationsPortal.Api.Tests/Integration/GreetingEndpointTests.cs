using System.Net;
using System.Net.Http.Json;
using Downs.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Integration;

public sealed class GreetingEndpointTests(SqlServerFixture sqlServer) : IDisposable
{
    private const string PortalOrigin = "http://localhost:5173";
    private const string AllowedOriginHeader = "Access-Control-Allow-Origin";

    private readonly WebApplicationFactory<Program> _factory = PortalApi.Create();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Greeting_SignedIn_ReturnsGreeting()
    {
        var database = await SignInDatabase.CreateAsync(sqlServer);
        using var factory = PortalApi.Create(database.ConnectionString);
        using var browser = PortalApi.OpenBrowser(factory);
        var tokens = await browser.GetTokensAsync();

        using var response = await browser.CallApiAsync("/api/greeting", tokens.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(
            TestContext.Current.CancellationToken
        );
        Assert.Equal("Hello from the DOWNS API", body?["message"]);
    }

    [Theory]
    [InlineData("/api/greeting")]
    [InlineData("/api/unknown")]
    public async Task Address_WithoutSignIn_Returns401(string address)
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/greeting", "authorization")]
    [InlineData("POST", "/connect/token", "")]
    public async Task Preflight_FromPortalOrigin_IsAllowed(
        string method,
        string address,
        string header
    )
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, address);
        request.Headers.Add("Origin", PortalOrigin);
        request.Headers.Add("Access-Control-Request-Method", method);
        if (header.Length > 0)
        {
            request.Headers.Add("Access-Control-Request-Headers", header);
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(PortalOrigin, Assert.Single(response.Headers.GetValues(AllowedOriginHeader)));
        Assert.Contains(
            method,
            response.Headers.GetValues("Access-Control-Allow-Methods").Single()
        );
        if (header.Length > 0)
        {
            Assert.Contains(
                header,
                response.Headers.GetValues("Access-Control-Allow-Headers").Single(),
                StringComparison.OrdinalIgnoreCase
            );
        }
    }

    [Fact]
    public async Task Greeting_FromPortalOrigin_IsAllowed()
    {
        using var response = await GetGreetingFromOriginAsync(_factory, PortalOrigin);

        // The page needs to read a refusal too, to know that it must sign in
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.TryGetValues(AllowedOriginHeader, out var allowedOrigins));
        Assert.Equal("http://localhost:5173", Assert.Single(allowedOrigins));
    }

    [Fact]
    public async Task Greeting_WhenPortalOriginSettingEndsWithSlash_AllowsPortalOrigin()
    {
        using var factory = PortalApi.Create(portalOrigin: "http://localhost:5173/");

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

        Assert.False(response.Headers.Contains(AllowedOriginHeader));
    }

    [Fact]
    public async Task Greeting_LogsEntryAtDebug_AndNeverTheUrl()
    {
        var database = await SignInDatabase.CreateAsync(sqlServer);
        using var logs = new CapturingLoggerProvider();
        using var factory = PortalApi
            .Create(database.ConnectionString)
            .WithWebHostBuilder(host =>
                host.ConfigureLogging(logging => logging.AddProvider(logs))
            );
        using var browser = PortalApi.OpenBrowser(factory);
        var tokens = await browser.GetTokensAsync();

        using var response = await browser.CallApiAsync(
            "/api/greeting?marker=do-not-log",
            tokens.AccessToken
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
}
