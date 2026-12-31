using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Downs.Modules.Users.Handlers;
using Downs.Testing;
using Xunit;

namespace Downs.SignIn.Tests.Integration;

public sealed class RenewalTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Renewal_At29Minutes_GivesWorkingTokens()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(29));

        var renewed = await RenewAsync(browser, tokens);

        using var call = await browser.CallApiAsync(
            SignInHost.UnmarkedEndpoint,
            renewed.AccessToken
        );
        Assert.Equal(HttpStatusCode.OK, call.StatusCode);
        Assert.NotEqual(tokens.RefreshToken, renewed.RefreshToken);
    }

    [Fact]
    public async Task Renewal_KeepsWhoAndWhen_AndNoNamesInTheIdToken()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(10));

        var renewed = await RenewAsync(browser, tokens);

        var before = TokenTests.ReadClaims(tokens.IdToken);
        var after = TokenTests.ReadClaims(renewed.IdToken);
        foreach (var claim in new[] { "sub", "sid", "auth_time", "aud" })
        {
            Assert.Equal(before.GetProperty(claim).ToString(), after.GetProperty(claim).ToString());
        }

        Assert.False(after.TryGetProperty("given_name", out _));
        Assert.False(after.TryGetProperty("family_name", out _));
        using var userInfo = await browser.CallApiAsync("/connect/userinfo", renewed.AccessToken);
        var body = await userInfo.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        Assert.Equal(SignInFlow.FirstName, body.GetProperty("given_name").GetString());
    }

    [Fact]
    public async Task Renewal_At30Minutes_IsRefused()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(30));

        await AssertIsRefusedAsync(browser, tokens);
    }

    [Fact]
    public async Task Renewal_8HoursAfterThePassword_IsRefused()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        for (var minutes = 25; minutes < 8 * 60; minutes += 25)
        {
            host.Clock.Advance(TimeSpan.FromMinutes(25));
            tokens = await RenewAsync(browser, tokens);
        }

        // The last renewal was at 7 hours 55 minutes
        host.Clock.Advance(TimeSpan.FromMinutes(5));

        await AssertIsRefusedAsync(browser, tokens);
    }

    [Fact]
    public async Task Renewal_AfterTheSessionEnded_IsRefused()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        await EndSessionAsync(host, tokens);

        await AssertIsRefusedAsync(browser, tokens);
    }

    [Fact]
    public async Task Renewal_AfterANewPassword_IsRefused()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        await host.Database.RunAsync<AccountsHandler>(async accounts =>
            Assert.True(
                await accounts.SetPasswordAsync(SignInFlow.Username, "another horse battery")
            )
        );

        await AssertIsRefusedAsync(browser, tokens);
    }

    [Fact]
    public async Task Renewal_SameTokenWithin30Seconds_WorksAgain()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        await RenewAsync(browser, tokens);
        host.Clock.Advance(TimeSpan.FromSeconds(29));

        await RenewAsync(browser, tokens);
    }

    [Fact]
    public async Task Renewal_SameTokenLater_CancelsTheSignInsTokens()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        var renewed = await RenewAsync(browser, tokens);
        host.Clock.Advance(TimeSpan.FromSeconds(31));

        await AssertIsRefusedAsync(browser, tokens);
        await AssertIsRefusedAsync(browser, renewed);
    }

    [Fact]
    public async Task Renewal_WithoutDatabase_IsAServerErrorAndWorksLater()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        host.BreakDatabase();

        using var response = await browser.SendRefreshTokenAsync(tokens.RefreshToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        host.RepairDatabase();
        await RenewAsync(browser, tokens);
    }

    [Fact]
    public async Task Code_AfterTheSessionEnded_IsRefused()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        var portalPage = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        await EndSessionAsync(host, tokens);

        using var response = await browser.SendCodeAsync(portalPage.Address);

        await AssertIsRefusalAsync(response);
    }

    private static Task EndSessionAsync(SignInHost host, SignInTokens tokens)
    {
        var sessionId = TokenTests.ReadClaims(tokens.IdToken).GetProperty("sid").GetGuid();
        return host.Database.RunAsync<SessionsHandler>(sessions =>
            sessions.EndAsync(sessionId, TestContext.Current.CancellationToken)
        );
    }

    private static async Task<SignInTokens> RenewAsync(SignInFlow browser, SignInTokens tokens)
    {
        using var response = await browser.SendRefreshTokenAsync(tokens.RefreshToken);
        return await SignInFlow.ReadTokensAsync(response);
    }

    private static async Task AssertIsRefusedAsync(SignInFlow browser, SignInTokens tokens)
    {
        using var response = await browser.SendRefreshTokenAsync(tokens.RefreshToken);
        await AssertIsRefusalAsync(response);
    }

    private static async Task AssertIsRefusalAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        Assert.Equal("invalid_grant", body.GetProperty("error").GetString());
    }
}
