using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Downs.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.SignIn.Tests.Integration;

public sealed class TokenTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task UserInfo_HasTheNames_WithoutTheDatabase()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        host.BreakDatabase();

        using var response = await browser.CallApiAsync("/connect/userinfo", tokens.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonSerializer.Deserialize<Dictionary<string, string>>(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        )!;
        Assert.Equal(["family_name", "given_name", "sub"], body.Keys.Order());
        Assert.Equal(SignInFlow.FirstName, body["given_name"]);
        Assert.Equal(SignInFlow.LastName, body["family_name"]);
        Assert.Equal(ReadClaims(tokens.IdToken).GetProperty("sub").GetString(), body["sub"]);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task IdToken_HoldsNoNames()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        var tokens = await browser.GetTokensAsync();

        var claims = ReadClaims(tokens.IdToken);
        // An exact list, so a new claim has to be checked before it goes into a web address
        Assert.Equal(
            [
                "at_hash",
                "aud",
                "auth_time",
                "azp",
                "exp",
                "iat",
                "iss",
                "nonce",
                "oi_au_id",
                "oi_tkn_id",
                "sid",
                "sub",
            ],
            claims.EnumerateObject().Select(claim => claim.Name).Order()
        );
        Assert.Equal(
            host.Clock.GetUtcNow().ToUnixTimeSeconds(),
            claims.GetProperty("auth_time").GetInt64()
        );
    }

    [Fact]
    public async Task Endpoint_WithoutARule_Returns401()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        using var withNothing = await browser.OpenAsync(SignInHost.UnmarkedEndpoint);
        await browser.SignInAsync();
        using var withCookieOnly = await browser.OpenAsync(SignInHost.UnmarkedEndpoint);
        using var userInfoWithCookieOnly = await browser.OpenAsync("/connect/userinfo");

        Assert.NotNull(browser.SessionCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, withNothing.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withCookieOnly.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, userInfoWithCookieOnly.StatusCode);
    }

    [Fact]
    public async Task Endpoint_AccessTokenOlderThan5Minutes_Returns401()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();

        host.Clock.Advance(TimeSpan.FromSeconds(299));
        Assert.Equal(HttpStatusCode.OK, await CallAsync(browser, tokens.AccessToken));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(browser, tokens.AccessToken));
    }

    [Fact]
    public async Task Endpoint_AlteredTokenOrIdToken_Returns401()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        var middle = tokens.AccessToken.Length / 2;
        var altered =
            tokens.AccessToken[..middle]
            + (tokens.AccessToken[middle] == 'A' ? 'B' : 'A')
            + tokens.AccessToken[(middle + 1)..];

        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(browser, altered));
        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(browser, tokens.IdToken));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Endpoint_TokenFromAnotherPortalOrKey_Returns401(bool isAnotherKey)
    {
        var database = await SignInDatabase.CreateAsync(sqlServer);
        await using var host = await SignInHost.StartAsync(database);
        using var otherKey = RSA.Create(2048);
        await using var otherHost = await SignInHost.StartAsync(
            database,
            isAnotherKey ? new() { SigningKey = otherKey } : new() { ApiAudience = "another-api" }
        );
        using var browser = host.OpenBrowser();
        using var otherBrowser = otherHost.OpenBrowser();

        var token = (await otherBrowser.GetTokensAsync()).AccessToken;

        Assert.Equal(HttpStatusCode.OK, await CallAsync(otherBrowser, token));
        Assert.Equal(HttpStatusCode.Unauthorized, await CallAsync(browser, token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Logging:LogLevel:Microsoft.AspNetCore.Hosting")]
    [InlineData("Logging:LogLevel:OpenIddict.Server.OpenIddictServerDispatcher")]
    // Settings for one log destination win over those for all of them
    [InlineData("Logging:Downs.Testing.CapturingLoggerProvider:LogLevel:Default")]
    public async Task Logs_WithAnySettings_HoldNothingPrivate(string? traceSetting)
    {
        await using var host = await SignInHost.StartAsync(
            sqlServer,
            new() { TraceSetting = traceSetting }
        );
        using var browser = host.OpenBrowser();
        var signInPage = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        await host.SendRefusedFormAsync(browser, signInPage, "nobody.example");
        await host.SendRefusedFormAsync(browser, signInPage);
        var portalPage = await browser.SignInAsync();
        using var wrongVerifier = await browser.SendCodeAsync(portalPage.Address, "wrong-verifier");
        using var secondBrowser = host.OpenBrowser();
        var tokens = await secondBrowser.GetTokensAsync();
        using var userInfo = await browser.CallApiAsync("/connect/userinfo", tokens.AccessToken);
        using var refused = await browser.CallApiAsync("/connect/userinfo", tokens.IdToken);
        using var renewal = await browser.SendRefreshTokenAsync(tokens.RefreshToken);
        var renewed = await SignInFlow.ReadTokensAsync(renewal);
        var sessionCookie = browser.SessionCookie!;
        host.BreakDatabase();
        await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        await browser.BrowseAsync(SignInFlow.CreateSignOutAddress(tokens.IdToken));
        host.RepairDatabase();
        await browser.BrowseAsync(SignInFlow.CreateSignOutAddress(tokens.IdToken));
        await browser.BrowseAsync(SignInFlow.CreateSignOutAddress("altered.id.token"));
        using var refusedRenewal = await browser.SendRefreshTokenAsync(renewed.RefreshToken);
        Assert.Equal(HttpStatusCode.BadRequest, refusedRenewal.StatusCode);

        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Debug);
        string[] privateValues =
        [
            "pat.example",
            "nobody.example",
            SignInFlow.FirstName,
            "Example",
            "horse battery",
            "test-state",
            "test-nonce",
            "wrong-verifier",
            "code_challenge",
            "code=",
            "?",
            sessionCookie,
            secondBrowser.SessionCookie!,
            new Uri(portalPage.Address).Query[6..40],
            tokens.AccessToken[..40],
            tokens.IdToken.Split('.')[1][..40],
            tokens.RefreshToken[..40],
            renewed.RefreshToken[..40],
            "altered.id.token",
        ];
        foreach (var value in privateValues)
        {
            Assert.DoesNotContain(host.Logs.Entries, entry => entry.Message.Contains(value));
        }
    }

    private static async Task<HttpStatusCode> CallAsync(SignInFlow browser, string token)
    {
        using var response = await browser.CallApiAsync(SignInHost.UnmarkedEndpoint, token);
        return response.StatusCode;
    }

    internal static JsonElement ReadClaims(string token)
    {
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight((payload.Length + 3) / 4 * 4, '=');
        return JsonDocument
            .Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)))
            .RootElement;
    }
}
