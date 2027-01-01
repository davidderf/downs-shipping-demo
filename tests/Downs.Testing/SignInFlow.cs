using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Downs.Testing;

/// <summary>
/// Signs in over HTTP as one browser would: it keeps cookies, and stops at each redirect so that
/// tests can look at it.
/// </summary>
public sealed partial class SignInFlow(HttpMessageHandler api, string apiAddress) : IDisposable
{
    public const string ClientId = "operations-portal";
    public const string Username = "pat.example";
    public const string Password = "correct horse battery";
    public const string FirstName = "Zoë";
    public const string LastName = "O'Example";
    public static readonly Uri PortalAddress = new("http://localhost:5173/");

    private readonly HttpClient _client = new(api) { BaseAddress = new Uri(apiAddress) };
    private readonly string _codeVerifier = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public CookieContainer Cookies { get; } = new();

    public string? SessionCookie =>
        Cookies.GetCookies(_client.BaseAddress!)["sign-in-session"]?.Value;

    public string CreateAuthorizeAddress(
        string clientId = ClientId,
        string? returnPage = null,
        string? endedSession = null
    )
    {
        var challenge = Convert
            .ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(_codeVerifier)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        returnPage ??= PortalAddress.AbsoluteUri;
        var address =
            $"/connect/authorize?client_id={clientId}&response_type=code&scope=openid%20offline_access"
            + $"&redirect_uri={Uri.EscapeDataString(returnPage)}&state=test-state"
            + $"&nonce=test-nonce&code_challenge={challenge}&code_challenge_method=S256";
        return endedSession is null ? address : $"{address}&ended_session={endedSession}";
    }

    public static string CreateSignOutAddress(string? idToken, string? returnPage = null)
    {
        returnPage ??= PortalAddress.AbsoluteUri;
        var address =
            $"/connect/logout?post_logout_redirect_uri={Uri.EscapeDataString(returnPage)}";
        return idToken is null ? address : $"{address}&id_token_hint={idToken}";
    }

    public Task<HttpResponseMessage> OpenAsync(string address) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, address));

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        var address = new Uri(_client.BaseAddress!, request.RequestUri!);
        var cookies = Cookies.GetCookieHeader(address);
        if (cookies.Length > 0)
        {
            request.Headers.Add("Cookie", cookies);
        }

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        if (response.Headers.TryGetValues("Set-Cookie", out var newCookies))
        {
            foreach (var cookie in newCookies)
            {
                Cookies.SetCookies(address, cookie);
            }
        }

        return response;
    }

    /// <summary>Follows redirects until the API shows a page or sends the browser elsewhere.</summary>
    public async Task<BrowserPage> BrowseAsync(string address)
    {
        for (var redirects = 0; redirects < 10; redirects++)
        {
            var response = await OpenAsync(address);
            if (response.Headers.Location is not { } location)
            {
                return await BrowserPage.ReadAsync(address, response);
            }

            var next = new Uri(new Uri(_client.BaseAddress!, address), location);
            if (next.Authority != _client.BaseAddress!.Authority)
            {
                return new(next.AbsoluteUri, response, "");
            }

            address = next.PathAndQuery;
        }

        throw new InvalidOperationException("The API kept redirecting.");
    }

    /// <summary>Fills in the sign-in page and sends it, without following the answer.</summary>
    public Task<HttpResponseMessage> SendFormAsync(
        BrowserPage signInPage,
        string username = Username,
        string password = Password
    )
    {
        var formToken = FormTokenPattern().Match(signInPage.Html).Groups[1].Value;
        return SendAsync(
            new(HttpMethod.Post, signInPage.Address)
            {
                Content = new FormUrlEncodedContent([
                    new("username", username),
                    new("password", password),
                    new("__RequestVerificationToken", formToken),
                ]),
            }
        );
    }

    /// <summary>Goes from the portal's page to the sign-in page, and back with a code.</summary>
    public async Task<BrowserPage> SignInAsync(string? authorizeAddress = null)
    {
        var signInPage = await BrowseAsync(authorizeAddress ?? CreateAuthorizeAddress());
        using var response = await SendFormAsync(signInPage);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return await BrowseAsync(response.Headers.Location!.OriginalString);
    }

    public async Task<HttpResponseMessage> SendCodeAsync(
        string portalAddress,
        string? verifier = null
    )
    {
        Assert.StartsWith(PortalAddress.AbsoluteUri, portalAddress);
        var code = CodePattern().Match(portalAddress).Groups[1].Value;
        Assert.NotEmpty(code);
        return await SendAsync(
            new(HttpMethod.Post, "/connect/token")
            {
                Content = new FormUrlEncodedContent([
                    new("grant_type", "authorization_code"),
                    new("client_id", ClientId),
                    new("redirect_uri", PortalAddress.AbsoluteUri),
                    new("code", Uri.UnescapeDataString(code)),
                    new("code_verifier", verifier ?? _codeVerifier),
                ]),
            }
        );
    }

    /// <summary>The whole flow, from opening the portal to having its tokens.</summary>
    public async Task<SignInTokens> GetTokensAsync()
    {
        var portalPage = await SignInAsync();
        using var response = await SendCodeAsync(portalPage.Address);
        return await ReadTokensAsync(response);
    }

    /// <summary>Exchanges a refresh token for new tokens.</summary>
    public Task<HttpResponseMessage> SendRefreshTokenAsync(string refreshToken) =>
        SendAsync(
            new(HttpMethod.Post, "/connect/token")
            {
                Content = new FormUrlEncodedContent([
                    new("grant_type", "refresh_token"),
                    new("client_id", ClientId),
                    new("refresh_token", refreshToken),
                ]),
            }
        );

    public static async Task<SignInTokens> ReadTokensAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        return new(
            body.GetProperty("access_token").GetString()!,
            body.GetProperty("id_token").GetString()!,
            body.GetProperty("refresh_token").GetString()!
        );
    }

    public Task<HttpResponseMessage> CallApiAsync(string address, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Authorization = new("Bearer", accessToken);
        return SendAsync(request);
    }

    public void Dispose() => _client.Dispose();

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex FormTokenPattern();

    [GeneratedRegex("[?&]code=([^&]+)")]
    private static partial Regex CodePattern();
}

/// <param name="Address">Where the browser ended up.</param>
public sealed record BrowserPage(string Address, HttpResponseMessage Response, string Html)
{
    public static async Task<BrowserPage> ReadAsync(string address, HttpResponseMessage response) =>
        new(
            address,
            response,
            WebUtility.HtmlDecode(
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
            )
        );
}

public sealed record SignInTokens(string AccessToken, string IdToken, string RefreshToken);
