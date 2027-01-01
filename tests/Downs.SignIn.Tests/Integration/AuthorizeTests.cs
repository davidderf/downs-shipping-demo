using System.Net;
using System.Net.Sockets;
using Downs.Modules.Users.Database;
using Downs.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.SignIn.Tests.Integration;

public sealed class AuthorizeTests(SqlServerFixture sqlServer)
{
    private const string TroubleMessage =
        "We're having trouble signing you in. Please try again in a few minutes.";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Authorize_WithoutCookie_ShowsSignInPage(bool isDatabaseDown)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        if (isDatabaseDown)
        {
            host.BreakDatabase();
        }

        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        AssertIsSignInPage(page);
    }

    [Fact]
    public async Task Authorize_WithLiveCookie_SkipsSignIn()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        await browser.SignInAsync();

        using var response = await browser.OpenAsync(browser.CreateAuthorizeAddress());

        using var tokens = await browser.SendCodeAsync(response.Headers.Location!.AbsoluteUri);
        Assert.Equal(HttpStatusCode.OK, tokens.StatusCode);
    }

    [Fact]
    public async Task Authorize_WithCookieOfAnOverSession_ShowsSignInPage()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        await browser.SignInAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(30));

        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        AssertIsSignInPage(page);
        Assert.Null(browser.SessionCookie);
    }

    [Fact]
    public async Task Authorize_WithUnreadableCookie_ShowsSignInPageWithoutTheDatabase()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        browser.Cookies.Add(new Cookie("sign-in-session", "altered", "/", "localhost"));
        host.BreakDatabase();

        AssertIsSignInPage(await browser.BrowseAsync(browser.CreateAuthorizeAddress()));
    }

    [Fact]
    public async Task Authorize_WithCookieAndNoDatabase_KeepsCookie()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        await browser.SignInAsync();
        var cookie = browser.SessionCookie;
        host.BreakDatabase();
        var address = browser.CreateAuthorizeAddress();

        var page = await browser.BrowseAsync(address);

        AssertIsTroublePage(page, address);
        Assert.Equal(cookie, browser.SessionCookie);
        var error = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Error);
        Assert.Contains("SqlException", error.Message);
        Assert.DoesNotContain("Login failed", error.Message);
        host.RepairDatabase();
        var portalPage = await browser.BrowseAsync(address);
        Assert.StartsWith(SignInFlow.PortalAddress.AbsoluteUri, portalPage.Address);
    }

    [Fact]
    public async Task Authorize_DatabaseNeverAnswers_ShowsTroubleAfterAMinute()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        await browser.SignInAsync();
        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();
        host.FreezeDatabase((IPEndPoint)silentServer.LocalEndpoint);
        var address = browser.CreateAuthorizeAddress();

        var opening = browser.BrowseAsync(address);
        using var connection = await silentServer
            .AcceptTcpClientAsync(TestContext.Current.CancellationToken)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        host.Clock.Advance(TimeSpan.FromSeconds(59));
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.False(opening.IsCompleted);
        host.Clock.Advance(TimeSpan.FromSeconds(1));

        AssertIsTroublePage(
            await opening.WaitAsync(
                TimeSpan.FromSeconds(10),
                TestContext.Current.CancellationToken
            ),
            address
        );
    }

    [Fact]
    public async Task SignIn_DatabaseNeverAnswers_ShowsTroubleAfterAMinute()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();
        host.FreezeDatabase((IPEndPoint)silentServer.LocalEndpoint);

        var answer = browser.SendFormAsync(page);
        using var connection = await silentServer
            .AcceptTcpClientAsync(TestContext.Current.CancellationToken)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        host.Clock.Advance(TimeSpan.FromSeconds(60));

        using var response = await answer.WaitAsync(
            TimeSpan.FromSeconds(10),
            TestContext.Current.CancellationToken
        );
        var troublePage = await BrowserPage.ReadAsync(page.Address, response);
        Assert.Contains(TroubleMessage, troublePage.Html);
    }

    [Theory]
    [InlineData(SignInFlow.Username)]
    [InlineData("nobody.example")]
    public async Task SignIn_TooManyAtOnceForOneUsername_ShowsTroubleAtOnce(string username)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();
        host.FreezeDatabase((IPEndPoint)silentServer.LocalEndpoint);
        using var waiting = host.OpenBrowser();
        var waitingPage = await waiting.BrowseAsync(waiting.CreateAuthorizeAddress());
        var answers = Enumerable
            .Range(0, 3)
            .Select(_ => waiting.SendFormAsync(waitingPage, username))
            .ToList();
        await host.WaitForLogsAsync("Signing someone in", 3);

        using var response = await browser
            .SendFormAsync(page, username.ToUpperInvariant())
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var troublePage = await BrowserPage.ReadAsync(page.Address, response);
        Assert.Contains(TroubleMessage, troublePage.Html);
        Assert.All(answers, answer => Assert.False(answer.IsCompleted));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData(false, "Sign-in request cancelled, the browser stopped waiting")]
    [InlineData(true, "Sign-in cancelled, the browser stopped waiting")]
    public async Task BrowserStopsWaiting_IsNotAnError(bool isSendingForm, string expectedLog)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        if (!isSendingForm)
        {
            // Only a browser with a cookie needs the database here
            await browser.SignInAsync();
        }

        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();
        host.FreezeDatabase((IPEndPoint)silentServer.LocalEndpoint);

        var answer = isSendingForm
            ? browser.SendFormAsync(page)
            : browser.OpenAsync(browser.CreateAuthorizeAddress());
        using var connection = await silentServer
            .AcceptTcpClientAsync(TestContext.Current.CancellationToken)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        // Closes the browser, which abandons its request
        browser.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => answer);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!host.Logs.Entries.Contains((LogLevel.Information, expectedLog)))
        {
            await Task.Delay(10, limit.Token);
        }

        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task Token_WithoutDatabase_IsAServerErrorAndNotARefusal()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var portalPage = await browser.SignInAsync();
        host.BreakDatabase();

        using var response = await browser.SendCodeAsync(portalPage.Address);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(
            """{"error":"temporarily_unavailable"}""",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task Authorize_TheBrowsersSessionEnded_AsksForThePasswordWithoutTheDatabase()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var endedSession = await SignInAndReadSessionIdAsync(browser);
        host.BreakDatabase();

        var page = await browser.BrowseAsync(
            browser.CreateAuthorizeAddress(endedSession: endedSession)
        );

        AssertIsSignInPage(page);
        Assert.Null(browser.SessionCookie);
        host.RepairDatabase();
        using var response = await browser.SendFormAsync(page);
        var portalPage = await browser.BrowseAsync(response.Headers.Location!.OriginalString);
        using var tokens = await browser.SendCodeAsync(portalPage.Address);
        Assert.Equal(HttpStatusCode.OK, tokens.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Authorize_AnotherSessionEnded_KeepsTheBrowsersSession(bool isOlderSession)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var olderSession = await SignInAndReadSessionIdAsync(browser);
        var newerSession = await SignInAndReadSessionIdAsync(browser, olderSession);
        Assert.NotEqual(olderSession, newerSession);

        var portalPage = await browser.BrowseAsync(
            browser.CreateAuthorizeAddress(
                endedSession: isOlderSession ? olderSession : "not-a-session"
            )
        );

        using var response = await browser.SendCodeAsync(portalPage.Address);
        var tokens = await SignInFlow.ReadTokensAsync(response);
        Assert.Equal(newerSession, ReadSessionId(tokens));
        Assert.NotNull(browser.SessionCookie);
    }

    [Theory]
    [InlineData("other-client", "http://localhost:5173/")]
    [InlineData(SignInFlow.ClientId, "https://other.example.com/")]
    [InlineData(SignInFlow.ClientId, "http://localhost:5173/other")]
    public async Task Authorize_UnknownClientOrReturnPage_IsRefused(
        string clientId,
        string returnPage
    )
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        await browser.SignInAsync();

        using var response = await browser.OpenAsync(
            browser.CreateAuthorizeAddress(clientId, returnPage)
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Theory]
    [InlineData("https://other.example.com")]
    [InlineData("//other.example.com")]
    public async Task TroublePage_OtherReturnAddress_IsRefused(string returnAddress)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        using var response = await browser.OpenAsync(
            $"/sign-in/trouble?returnAddress={Uri.EscapeDataString(returnAddress)}"
        );

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(SignInFlow.PortalAddress, response.Headers.Location);
    }

    [Fact]
    public async Task Authorize_AfterANewPassword_ShowsSignInPage()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        await browser.SignInAsync();
        await host.Database.RunAsync<UsersDbContext>(context =>
            context.Users.ExecuteUpdateAsync(
                users => users.SetProperty(user => user.SecurityStamp, "changed"),
                TestContext.Current.CancellationToken
            )
        );

        AssertIsSignInPage(await browser.BrowseAsync(browser.CreateAuthorizeAddress()));
    }

    private static async Task<string> SignInAndReadSessionIdAsync(
        SignInFlow browser,
        string? endedSession = null
    )
    {
        var portalPage = await browser.SignInAsync(
            browser.CreateAuthorizeAddress(endedSession: endedSession)
        );
        using var response = await browser.SendCodeAsync(portalPage.Address);
        return ReadSessionId(await SignInFlow.ReadTokensAsync(response));
    }

    private static string ReadSessionId(SignInTokens tokens) =>
        TokenTests.ReadClaims(tokens.IdToken).GetProperty("sid").GetString()!;

    private static void AssertIsSignInPage(BrowserPage page)
    {
        Assert.Equal(HttpStatusCode.OK, page.Response.StatusCode);
        Assert.Contains("type=\"password\"", page.Html);
        Assert.DoesNotContain("role=\"alert\"", page.Html);
    }

    private static void AssertIsTroublePage(BrowserPage page, string authorizeAddress)
    {
        Assert.Contains(TroubleMessage, page.Html);
        Assert.Contains("Try again", page.Html);
        Assert.Contains($"href=\"{authorizeAddress}\"", page.Html);
        Assert.DoesNotContain("type=\"password\"", page.Html);
    }
}
