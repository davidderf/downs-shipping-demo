using System.Net;
using System.Net.Sockets;
using Downs.Testing;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.SignIn.Tests.Integration;

public sealed class SignOutTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task SignOut_EndsSession_RemovesCookie_AndReturnsToPortal()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();

        var page = await browser.BrowseAsync(SignInFlow.CreateSignOutAddress(tokens.IdToken));

        Assert.Equal(SignInFlow.PortalAddress.AbsoluteUri, page.Address);
        Assert.True(page.Response.Headers.CacheControl?.NoStore);
        Assert.Null(browser.SessionCookie);
        await AssertHasEndedAsync(browser, tokens);
    }

    [Fact]
    public async Task SignOut_WithoutCookie_EndsSession()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        using var browserWithoutCookie = host.OpenBrowser();

        var page = await browserWithoutCookie.BrowseAsync(
            SignInFlow.CreateSignOutAddress(tokens.IdToken)
        );

        Assert.Equal(SignInFlow.PortalAddress.AbsoluteUri, page.Address);
        await AssertHasEndedAsync(browser, tokens);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(29)]
    public async Task SignOut_WithAnOldIdToken_EndsSession(int minutes)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(minutes));

        await browser.BrowseAsync(SignInFlow.CreateSignOutAddress(tokens.IdToken));

        await AssertHasEndedAsync(browser, tokens);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignOut_MissingOrAlteredIdToken_EndsNoSession(bool isAltered)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        var middle = tokens.IdToken.Length / 2;
        var altered =
            tokens.IdToken[..middle]
            + (tokens.IdToken[middle] == 'A' ? 'B' : 'A')
            + tokens.IdToken[(middle + 1)..];

        var page = await browser.BrowseAsync(
            SignInFlow.CreateSignOutAddress(isAltered ? altered : null)
        );

        // This browser is signed out even so, or the portal would sign the person straight back in
        Assert.Equal(SignInFlow.PortalAddress.AbsoluteUri, page.Address);
        Assert.Null(browser.SessionCookie);
        using var renewal = await browser.SendRefreshTokenAsync(tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, renewal.StatusCode);
    }

    [Fact]
    public async Task SignOut_ToAnotherWebsite_ReturnsToPortal()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();

        var page = await browser.BrowseAsync(
            SignInFlow.CreateSignOutAddress(tokens.IdToken, "https://other.example.com/")
        );

        Assert.Equal(SignInFlow.PortalAddress.AbsoluteUri, page.Address);
    }

    [Fact]
    public async Task SignOut_WithoutDatabase_RemovesCookie_AndCanBeTriedAgain()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        host.BreakDatabase();
        var address = SignInFlow.CreateSignOutAddress(tokens.IdToken);

        var page = await browser.BrowseAsync(address);

        Assert.Equal(HttpStatusCode.OK, page.Response.StatusCode);
        Assert.Contains("We couldn't finish signing you out.", page.Html);
        Assert.Contains($"Sign out of {SignInHost.PortalName}", page.Html);
        Assert.DoesNotContain("Sign in to", page.Html);
        Assert.Contains($"href=\"{address}\"", page.Html);
        Assert.Contains("Try again", page.Html);
        Assert.Null(browser.SessionCookie);
        Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Error);

        host.RepairDatabase();
        var portalPage = await browser.BrowseAsync(address);
        Assert.Equal(SignInFlow.PortalAddress.AbsoluteUri, portalPage.Address);
        await AssertHasEndedAsync(browser, tokens);
    }

    [Fact]
    public async Task SignOut_TabClosedWhileTheDatabaseWakes_StillSignsThisBrowserOut()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var tokens = await browser.GetTokensAsync();
        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();
        host.FreezeDatabase((IPEndPoint)silentServer.LocalEndpoint);
        var address = SignInFlow.CreateSignOutAddress(tokens.IdToken);

        // Only the first answer, because the tab closes before it follows the redirect
        using var response = await browser
            .OpenAsync(address)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(address, response.Headers.Location?.OriginalString);
        Assert.Null(browser.SessionCookie);
        host.RepairDatabase();
        var nextPage = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        Assert.StartsWith("/sign-in?", nextPage.Address);
    }

    [Theory]
    [InlineData("/sign-in/sign-out-trouble", "https://other.example.com")]
    [InlineData("/sign-in/sign-out-trouble", "//other.example.com")]
    [InlineData("/sign-in/sign-out-trouble", "/connect/authorize?client_id=x")]
    [InlineData("/sign-in/trouble", "/connect/logout?client_id=x")]
    [InlineData("/sign-in", "/connect/logout?client_id=x")]
    public async Task Pages_AddressThatIsNotTheirOwn_GoToPortal(string path, string returnAddress)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        using var response = await browser.OpenAsync(
            $"{path}?returnAddress={Uri.EscapeDataString(returnAddress)}"
        );

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(SignInFlow.PortalAddress, response.Headers.Location);
    }

    private static async Task AssertHasEndedAsync(SignInFlow browser, SignInTokens tokens)
    {
        using var renewal = await browser.SendRefreshTokenAsync(tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.BadRequest, renewal.StatusCode);
    }
}
