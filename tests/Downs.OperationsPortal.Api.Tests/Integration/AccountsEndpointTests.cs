using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Downs.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Integration;

public sealed class AccountsEndpointTests(SqlServerFixture sqlServer)
{
    private const string Accounts = "/api/accounts";
    private const string AccountPassword = "/api/accounts/password";
    private const string NewUsername = "sam.example";
    private const string NewPassword = "another horse battery";
    private const string KeyHeader = "X-Api-Key";

    private static readonly object NewAccount = new
    {
        username = NewUsername,
        firstName = "Sam",
        lastName = "Sample",
        password = NewPassword,
    };

    [Fact]
    public async Task Create_ReturnsTheAccount_AndItCanSignIn()
    {
        using var factory = await CreateApiAsync();

        using var response = await SendAsync(
            factory,
            HttpMethod.Post,
            Accounts,
            new
            {
                username = $" {NewUsername} ",
                firstName = "Zoë",
                lastName = "O'Sample",
                password = NewPassword,
            }
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(
            TestContext.Current.CancellationToken
        );
        Assert.Equal(["firstName", "id", "lastName", "username"], body!.Keys.Order());
        Assert.True(Guid.TryParse(body["id"], out _));
        Assert.Equal(NewUsername, body["username"]);
        Assert.Equal("Zoë", body["firstName"]);
        Assert.Equal("O'Sample", body["lastName"]);
        Assert.True(await CanSignInAsync(factory, NewUsername, NewPassword));
    }

    [Fact]
    public async Task Create_InvalidFields_SaysWhatToFixAndRepeatsNoValue()
    {
        using var factory = await CreateApiAsync();

        using var response = await SendAsync(
            factory,
            HttpMethod.Post,
            Accounts,
            new
            {
                username = "sam@example.com",
                firstName = "",
                password = "too short",
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadAsync(response);
        var errors = JsonDocument.Parse(body).RootElement.GetProperty("errors");
        Assert.Equal(
            ["firstName", "lastName", "password", "username"],
            errors.EnumerateObject().Select(error => error.Name).Order()
        );
        Assert.Contains("12 to 128 characters", errors.GetProperty("password")[0].GetString());
        Assert.DoesNotContain("sam@example.com", body);
        Assert.DoesNotContain("too short", body);
    }

    [Fact]
    public async Task Create_UsernameTaken_Returns409()
    {
        using var factory = await CreateApiAsync();

        using var response = await SendAsync(
            factory,
            HttpMethod.Post,
            Accounts,
            new
            {
                username = SignInFlow.Username.ToUpperInvariant(),
                firstName = "Sam",
                lastName = "Sample",
                password = NewPassword,
            }
        );

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("The username is taken.", await ReadAsync(response));
    }

    [Theory]
    [InlineData("POST", Accounts, "{\"username\": oops")]
    [InlineData("POST", Accounts, "")]
    [InlineData("POST", Accounts, "null")]
    [InlineData("PUT", AccountPassword, "{\"username\": 5}")]
    public async Task Request_WithUnreadableJson_Returns400WithoutDetails(
        string method,
        string address,
        string json
    )
    {
        using var factory = PortalApi.Create();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new(method), address)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(KeyHeader, PortalApi.AccountsKey);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain(PortalApi.AccountsKey, body);
    }

    [Fact]
    public async Task SetPassword_ReplacesThePassword()
    {
        using var factory = await CreateApiAsync();

        using var response = await SetPasswordAsync(factory, SignInFlow.Username, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await ReadAsync(response));
        Assert.True(await CanSignInAsync(factory, SignInFlow.Username, NewPassword));
        Assert.False(await CanSignInAsync(factory, SignInFlow.Username, SignInFlow.Password));
    }

    [Fact]
    public async Task SetPassword_UnknownUsernameOrBadPassword_GiveTheSameAnswer()
    {
        using var factory = await CreateApiAsync();

        using var unknownUsername = await SetPasswordAsync(factory, "nobody.example", NewPassword);
        using var shortPassword = await SetPasswordAsync(factory, SignInFlow.Username, "short");
        using var unknownAndShort = await SetPasswordAsync(factory, "nobody.example", "short");
        using var nothing = await SendAsync(factory, HttpMethod.Put, AccountPassword, new { });

        var answer = await ReadAsync(unknownUsername);
        Assert.Contains(
            "The password was not changed. Check the username, and that the password has 12 to 128 characters.",
            answer
        );
        foreach (var response in new[] { unknownUsername, shortPassword, unknownAndShort, nothing })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(answer, await ReadAsync(response));
            Assert.Equal(unknownUsername.Headers.ToString(), response.Headers.ToString());
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong-key")]
    public async Task Request_WithoutTheRightKey_Returns401AndChangesNothing(string? key)
    {
        using var factory = await CreateApiAsync();

        using var create = await SendAsync(factory, HttpMethod.Post, Accounts, NewAccount, key);
        using var setPassword = await SetPasswordAsync(
            factory,
            SignInFlow.Username,
            NewPassword,
            key
        );

        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, setPassword.StatusCode);
        Assert.False(await CanSignInAsync(factory, NewUsername, NewPassword));
        Assert.True(await CanSignInAsync(factory, SignInFlow.Username, SignInFlow.Password));
    }

    [Fact]
    public async Task Request_WithAnAccessToken_Returns401()
    {
        using var factory = await CreateApiAsync();
        using var browser = PortalApi.OpenBrowser(factory);
        var tokens = await browser.GetTokensAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, Accounts)
        {
            Content = JsonContent.Create(NewAccount),
        };
        request.Headers.Authorization = new("Bearer", tokens.AccessToken);

        using var response = await browser.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("", null)]
    [InlineData("", "any-key")]
    [InlineData("   ", "")]
    public async Task Request_WhenNoKeyIsSetUp_Returns401(string keySetting, string? key)
    {
        using var factory = PortalApi
            .Create()
            .WithWebHostBuilder(host => host.UseSetting("Accounts:ApiKey", keySetting));

        using var response = await SendAsync(factory, HttpMethod.Post, Accounts, NewAccount, key);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OtherEndpoint_WithTheAccountsKey_Returns401()
    {
        using var factory = PortalApi.Create();

        using var response = await SendAsync(factory, HttpMethod.Get, "/api/greeting", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Requests_MoreThan10AMinute_Return429ForThatNetworkAddressOnly()
    {
        using var factory = PortalApi.Create();

        // Both endpoints count together, and so do wrong keys
        for (var count = 1; count <= 10; count++)
        {
            Assert.Equal(401, await SendFromAsync("192.0.2.1", count % 2 == 0));
        }

        Assert.Equal(429, await SendFromAsync("192.0.2.1", isCreate: true));
        Assert.Equal(429, await SendFromAsync("192.0.2.1", isCreate: false));
        Assert.Equal(401, await SendFromAsync("192.0.2.2", isCreate: true));
        using var client = factory.CreateClient();
        using var other = await client.GetAsync(
            "/api/commit-version",
            TestContext.Current.CancellationToken
        );
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);

        async Task<int> SendFromAsync(string networkAddress, bool isCreate)
        {
            var context = await factory.Server.SendAsync(
                context =>
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(networkAddress);
                    context.Request.Method = isCreate ? "POST" : "PUT";
                    context.Request.Path = isCreate ? Accounts : AccountPassword;
                    context.Request.Headers[KeyHeader] = "wrong-key";
                },
                TestContext.Current.CancellationToken
            );
            return context.Response.StatusCode;
        }
    }

    [Fact]
    public async Task Requests_ThroughAzure_AreCountedForEachCaller()
    {
        // Azure's own setting for this, ASPNETCORE_FORWARDEDHEADERS_ENABLED, is set by Terraform
        using var factory = PortalApi
            .Create()
            .WithWebHostBuilder(host => host.UseSetting("ForwardedHeaders_Enabled", "true"));

        for (var count = 1; count <= 10; count++)
        {
            Assert.Equal(401, await SendForAsync("192.0.2.1:50000"));
        }

        Assert.Equal(429, await SendForAsync("192.0.2.1:50001"));
        // Azure adds the real address last, so a made-up one before it changes nothing
        Assert.Equal(429, await SendForAsync("192.0.2.3, 192.0.2.1:50002"));
        Assert.Equal(401, await SendForAsync("192.0.2.2:50000"));

        async Task<int> SendForAsync(string forwardedFor)
        {
            var context = await factory.Server.SendAsync(
                context =>
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse("169.254.0.1");
                    context.Request.Method = "POST";
                    context.Request.Path = Accounts;
                    context.Request.Headers["X-Forwarded-For"] = forwardedFor;
                    context.Request.Headers[KeyHeader] = "wrong-key";
                },
                TestContext.Current.CancellationToken
            );
            return context.Response.StatusCode;
        }
    }

    [Theory]
    [InlineData("POST", Accounts, "Failed to create an account")]
    [InlineData("PUT", AccountPassword, "Failed to set an account's password")]
    public async Task Request_WithoutDatabase_ReturnsNoDetails(
        string method,
        string address,
        string message
    )
    {
        var database = await SignInDatabase.CreateAsync(sqlServer);
        var broken = new SqlConnectionStringBuilder(database.ConnectionString)
        {
            UserID = "nobody",
        };
        using var logs = new CapturingLoggerProvider();
        using var factory = AddLogs(PortalApi.Create(broken.ConnectionString), logs);

        using var response = await SendAsync(factory, new(method), address, NewAccount);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("nobody", body);
        var error = Assert.Single(logs.Entries, entry => entry.Level >= LogLevel.Error);
        Assert.StartsWith(message, error.Message);
        Assert.Contains("SqlException", error.Message);
        Assert.DoesNotContain("nobody", error.Message);
    }

    [Fact]
    public async Task Logs_AtDebug_HoldNothingPrivate()
    {
        using var logs = new CapturingLoggerProvider();
        using var factory = AddLogs(await CreateApiAsync(), logs);

        using var created = await SendAsync(factory, HttpMethod.Post, Accounts, NewAccount);
        using var taken = await SendAsync(factory, HttpMethod.Post, Accounts, NewAccount);
        using var invalid = await SendAsync(
            factory,
            HttpMethod.Post,
            Accounts,
            new { username = "sam@example.com", password = "short-secret" }
        );
        using var changed = await SetPasswordAsync(factory, NewUsername, "changed horse battery");
        using var unknown = await SetPasswordAsync(factory, "nobody.example", NewPassword);
        using var wrongKey = await SetPasswordAsync(factory, NewUsername, NewPassword, "wrong-key");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Contains(logs.Entries, entry => entry.Level == LogLevel.Debug);
        string[] privateValues =
        [
            NewUsername,
            "sam@example.com",
            "nobody.example",
            "Sample",
            "horse battery",
            "short-secret",
            "wrong-key",
            PortalApi.AccountsKey,
        ];
        foreach (var value in privateValues)
        {
            Assert.DoesNotContain(logs.Entries, entry =>
                entry.Message.Contains(value, StringComparison.OrdinalIgnoreCase)
            );
        }
    }

    private async Task<WebApplicationFactory<Program>> CreateApiAsync() =>
        PortalApi.Create((await SignInDatabase.CreateAsync(sqlServer)).ConnectionString);

    private static WebApplicationFactory<Program> AddLogs(
        WebApplicationFactory<Program> factory,
        CapturingLoggerProvider logs
    ) =>
        factory.WithWebHostBuilder(host =>
            host.ConfigureLogging(logging => logging.AddProvider(logs))
        );

    private static Task<HttpResponseMessage> SetPasswordAsync(
        WebApplicationFactory<Program> factory,
        string username,
        string password
    ) => SetPasswordAsync(factory, username, password, PortalApi.AccountsKey);

    private static Task<HttpResponseMessage> SetPasswordAsync(
        WebApplicationFactory<Program> factory,
        string username,
        string password,
        string? key
    ) => SendAsync(factory, HttpMethod.Put, AccountPassword, new { username, password }, key);

    private static Task<HttpResponseMessage> SendAsync(
        WebApplicationFactory<Program> factory,
        HttpMethod method,
        string address,
        object? body
    ) => SendAsync(factory, method, address, body, PortalApi.AccountsKey);

    private static async Task<HttpResponseMessage> SendAsync(
        WebApplicationFactory<Program> factory,
        HttpMethod method,
        string address,
        object? body,
        string? key
    )
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(method, address);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (key is not null)
        {
            request.Headers.Add(KeyHeader, key);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static Task<string> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private static async Task<bool> CanSignInAsync(
        WebApplicationFactory<Program> factory,
        string username,
        string password
    )
    {
        using var browser = PortalApi.OpenBrowser(factory);
        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());
        using var response = await browser.SendFormAsync(page, username, password);
        return response.StatusCode == HttpStatusCode.Redirect;
    }
}
