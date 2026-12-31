using System.Net;
using System.Text.RegularExpressions;
using Downs.Modules.Users.Database;
using Downs.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.SignIn.Tests.Integration;

public sealed partial class SignInPageTests(SqlServerFixture sqlServer)
{
    private const string RefusedMessage = "Username or password is incorrect.";
    private const string TroubleMessage =
        "We're having trouble signing you in. Please try again in a few minutes.";

    [Fact]
    public async Task SignInPage_Opened_LogsNoWarning()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task SignIn_CorrectPassword_GivesTokens()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        var tokens = await browser.GetTokensAsync();

        using var response = await browser.CallApiAsync(
            SignInHost.UnmarkedEndpoint,
            tokens.AccessToken
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Code_WithAnotherVerifierOrUsedTwice_IsRefused()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var stolen = await browser.SignInAsync();
        using var wrongVerifier = await browser.SendCodeAsync(stolen.Address, new string('a', 43));
        Assert.Equal(HttpStatusCode.BadRequest, wrongVerifier.StatusCode);

        var used = await browser.SignInAsync(browser.CreateAuthorizeAddress(prompt: "login"));
        using var first = await browser.SendCodeAsync(used.Address);
        using var second = await browser.SendCodeAsync(used.Address);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
    }

    [Fact]
    public async Task SignIn_Refused_SaysOneThing()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        var unknown = await host.SendRefusedFormAsync(browser, page, "nobody.example");
        var wrong = await host.SendRefusedFormAsync(browser, page);
        for (var i = 0; i < 4; i++)
        {
            await host.SendRefusedFormAsync(browser, page);
        }

        var locked = await host.SendRefusedFormAsync(browser, page, password: SignInFlow.Password);

        Assert.Contains("role=\"alert\"", wrong.Html);
        Assert.Contains(RefusedMessage, wrong.Html);
        Assert.DoesNotContain(SignInFlow.Username, wrong.Html);
        Assert.DoesNotContain("wrong horse battery", wrong.Html);
        Assert.Equal(Describe(wrong), Describe(unknown));
        Assert.Equal(Describe(wrong), Describe(locked));
        Assert.Null(browser.SessionCookie);
    }

    [Theory]
    [InlineData("nobody.example", "wrong horse battery")]
    [InlineData(SignInFlow.Username, "wrong horse battery")]
    [InlineData(SignInFlow.Username, "")]
    [InlineData("locked", SignInFlow.Password)]
    public async Task SignIn_Refused_TakesTheMinimumTime(string username, string password)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        if (username == "locked")
        {
            username = SignInFlow.Username;
            await host.Database.RunAsync<UsersDbContext>(context =>
                context.Users.ExecuteUpdateAsync(
                    users =>
                        users.SetProperty(
                            user => user.LockoutEnd,
                            DateTimeOffset.UtcNow.AddMinutes(15)
                        ),
                    TestContext.Current.CancellationToken
                )
            );
        }

        var answer = browser.SendFormAsync(page, username, password);
        await host.WaitForFirstRefusalAsync();

        host.Clock.Advance(TimeSpan.FromMilliseconds(999));
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.False(answer.IsCompleted);
        host.Clock.Advance(TimeSpan.FromMilliseconds(1));
        using var response = await answer.WaitAsync(
            TimeSpan.FromSeconds(10),
            TestContext.Current.CancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SignIn_SentTwice_StillSignsIn()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        var responses = await Task.WhenAll(
            browser.SendFormAsync(page),
            browser.SendFormAsync(page)
        );
        using var afterBack = await browser.SendFormAsync(page);

        foreach (var response in responses.Append(afterBack))
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var portalPage = await browser.BrowseAsync(response.Headers.Location!.OriginalString);
            using var tokens = await browser.SendCodeAsync(portalPage.Address);
            Assert.Equal(HttpStatusCode.OK, tokens.StatusCode);
        }
    }

    [Fact]
    public async Task SignIn_PageOpenForADay_StillSignsIn()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        host.Clock.Advance(TimeSpan.FromHours(24));
        using var response = await browser.SendFormAsync(page);

        var portalPage = await browser.BrowseAsync(response.Headers.Location!.OriginalString);
        using var tokens = await browser.SendCodeAsync(portalPage.Address);
        Assert.Equal(HttpStatusCode.OK, tokens.StatusCode);
    }

    [Fact]
    public async Task SignIn_FormFromAnotherWebsite_ShowsThePageAgain()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        using var response = await browser.SendFormAsync(page with { Html = "" });

        var answer = await BrowserPage.ReadAsync(page.Address, response);
        Assert.Contains(TroubleMessage, answer.Html);
        Assert.Null(browser.SessionCookie);
        using var retried = await browser.SendFormAsync(answer);
        Assert.Equal(HttpStatusCode.Redirect, retried.StatusCode);
    }

    [Fact]
    public async Task SignIn_DatabaseUnreachable_ShowsTrouble()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        host.BreakDatabase();

        using var response = await browser.SendFormAsync(page, password: "wrong horse battery");

        var answer = await BrowserPage.ReadAsync(page.Address, response);
        Assert.Contains(TroubleMessage, answer.Html);
        Assert.Contains("role=\"alert\"", answer.Html);
        Assert.DoesNotContain(RefusedMessage, answer.Html);
        Assert.Null(browser.SessionCookie);
        var error = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Error);
        Assert.StartsWith("Could not check a password or start a session", error.Message);
        Assert.Contains("SqlException", error.Message);
        Assert.DoesNotContain("Login failed", error.Message);
        await host.Database.RunAsync<UsersDbContext>(async context =>
            Assert.Equal(
                0,
                (
                    await context.Users.SingleAsync(TestContext.Current.CancellationToken)
                ).AccessFailedCount
            )
        );
    }

    [Theory]
    [InlineData("https://other.example.com")]
    [InlineData("//other.example.com")]
    [InlineData("/other")]
    [InlineData("/connect/authorize.other.example.com?client_id=x")]
    [InlineData("/connect/authorize?client_id=x\r\nX-Injected: yes")]
    [InlineData(null)]
    public async Task SignIn_OtherReturnAddress_IsRefused(string? returnAddress)
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();
        var realPage = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        var address = returnAddress is null
            ? "/sign-in"
            : $"/sign-in?returnAddress={Uri.EscapeDataString(returnAddress)}";

        using var opened = await browser.OpenAsync(address);
        using var sent = await browser.SendFormAsync(realPage with { Address = address });

        foreach (var response in new[] { opened, sent })
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(SignInFlow.PortalAddress, response.Headers.Location);
        }

        Assert.Null(browser.SessionCookie);
    }

    [Fact]
    public async Task SignInPage_CannotBeFramedOrStored()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        var headers = page.Response.Headers;
        var policy = Assert.Single(headers.GetValues("Content-Security-Policy"));
        Assert.Contains("frame-ancestors 'none'", policy);
        // Chrome applies this to the redirect after the form too
        Assert.Contains("form-action 'self' http://localhost:5173", policy);
        Assert.True(headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(headers.GetValues("Referrer-Policy")));
    }

    [Fact]
    public async Task SignInPage_ShowsThePortalsNameAndLook()
    {
        await using var host = await SignInHost.StartAsync(sqlServer);
        using var browser = host.OpenBrowser();

        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        Assert.Contains($"Sign in to {SignInHost.PortalName}", page.Html);
        Assert.Contains("/look/theme.css", page.Html);
        Assert.Contains("/look/logo.svg", page.Html);
        Assert.DoesNotContain("role=\"alert\"", page.Html);
    }

    [Theory]
    [InlineData("Development", "http://localhost:5080", false)]
    [InlineData("Production", "https://api.example.com", true)]
    public async Task Cookies_AreOnlyForOurServer(string environment, string address, bool isSecure)
    {
        await using var host = await SignInHost.StartAsync(
            sqlServer,
            new() { Environment = environment, ApiAddress = address }
        );
        using var browser = host.OpenBrowser();
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        using var response = await browser.SendFormAsync(page);

        var cookies = page
            .Response.Headers.GetValues("Set-Cookie")
            .Concat(response.Headers.GetValues("Set-Cookie"))
            .ToList();
        Assert.Equal(2, cookies.Count);
        Assert.All(cookies, cookie =>
        {
            Assert.Contains("httponly", cookie);
            Assert.Contains("samesite=lax", cookie);
            Assert.DoesNotContain("expires", cookie);
            Assert.Equal(isSecure, cookie.Contains("secure"));
        });
    }

    // Everything a person or script could compare, except the form's random token
    private static string Describe(BrowserPage page) =>
        FormToken()
            .Replace($"{page.Response.StatusCode}\n{page.Response.Headers}\n{page.Html}", "");

    [GeneratedRegex("<input name=\"__RequestVerificationToken\"[^>]*>")]
    private static partial Regex FormToken();
}
