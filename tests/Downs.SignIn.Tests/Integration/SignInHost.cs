using System.Net;
using System.Security.Cryptography;
using Downs.Modules.Users.Database;
using Downs.Modules.Users.Extensions;
using Downs.SignIn.Extensions;
using Downs.SignIn.Models;
using Downs.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Xunit;

[assembly: AssemblyFixture(typeof(SqlServerFixture))]

namespace Downs.SignIn.Tests.Integration;

/// <summary>A small portal API that uses the library, with a clock that tests control.</summary>
internal sealed class SignInHost : IAsyncDisposable
{
    public const string UnmarkedEndpoint = "/test/no-rule";
    public const string PortalName = "Example Portal";
    private const string RefusalLog = "Sign-in refused";

    private static readonly RSA SharedSigningKey = RSA.Create(2048);
    private static readonly RSA SharedEncryptionKey = RSA.Create(2048);

    private readonly WebApplication _app;
    private readonly string _apiAddress;
    private string _connectionString;

    private SignInHost(SignInDatabase database, SignInHostOptions options)
    {
        Database = database;
        _connectionString = database.ConnectionString;
        _apiAddress = options.ApiAddress;
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = options.Environment }
        );
        if (options.TraceSetting is not null)
        {
            builder.Configuration[options.TraceSetting] = nameof(LogLevel.Trace);
        }

        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Trace).AddProvider(Logs);
        builder
            .Services.AddSingleton<TimeProvider>(Clock)
            .AddUsersModule(database.ConnectionString)
            // The module's own registration can't change its database while it runs
            .AddScoped(_ => new UsersDbContext(
                UsersDbContext.CreateOptions(new SqlConnection(_connectionString), true)
            ))
            .AddSignIn(
                new(
                    PortalName,
                    SignInFlow.PortalAddress,
                    SignInFlow.ClientId,
                    options.ApiAudience,
                    options.SigningKey ?? SharedSigningKey,
                    SharedEncryptionKey,
                    ["/look/theme.css"],
                    "/look/logo.svg"
                )
            );
        _app = builder.Build();
        _app.UseSignIn();
        _app.MapGet(UnmarkedEndpoint, () => "Private");
    }

    public SignInDatabase Database { get; }

    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public CapturingLoggerProvider Logs { get; } = new();

    public static async Task<SignInHost> StartAsync(
        SqlServerFixture sqlServer,
        SignInHostOptions? options = null
    ) => await StartAsync(await SignInDatabase.CreateAsync(sqlServer), options);

    public static async Task<SignInHost> StartAsync(
        SignInDatabase database,
        SignInHostOptions? options = null
    )
    {
        var host = new SignInHost(database, options ?? new());
        await host._app.StartAsync(TestContext.Current.CancellationToken);
        return host;
    }

    public SignInFlow OpenBrowser() => new(_app.GetTestServer().CreateHandler(), _apiAddress);

    /// <summary>The server refuses this login at once, so tests don't wait for retries.</summary>
    public void BreakDatabase() => ConnectTo(database => database.UserID = "nobody");

    /// <summary>Connects to a server that never answers.</summary>
    public void FreezeDatabase(IPEndPoint silentServer) =>
        ConnectTo(database => database.DataSource = $"127.0.0.1,{silentServer.Port}");

    public void RepairDatabase() => _connectionString = Database.ConnectionString;

    /// <summary>
    /// Sends the form, then moves the clock until the answer arrives, because a refusal waits.
    /// </summary>
    public async Task<BrowserPage> SendRefusedFormAsync(
        SignInFlow browser,
        BrowserPage signInPage,
        string username = SignInFlow.Username,
        string password = "wrong horse battery"
    )
    {
        var earlierRefusals = CountRefusals();
        var answer = browser.SendFormAsync(signInPage, username, password);
        while (!answer.IsCompleted)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            if (CountRefusals() > earlierRefusals)
            {
                Clock.Advance(TimeSpan.FromSeconds(2));
            }
        }

        return await BrowserPage.ReadAsync(signInPage.Address, await answer);
    }

    public Task WaitForFirstRefusalAsync() => WaitForLogsAsync(RefusalLog, 1);

    public async Task WaitForLogsAsync(string message, int count)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (CountLogs(message) < count)
        {
            await Task.Delay(10, limit.Token);
        }
    }

    private int CountRefusals() => CountLogs(RefusalLog);

    private int CountLogs(string message) => Logs.Entries.Count(entry => entry.Message == message);

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private void ConnectTo(Action<SqlConnectionStringBuilder> change)
    {
        var database = new SqlConnectionStringBuilder(Database.ConnectionString);
        change(database);
        _connectionString = database.ConnectionString;
    }
}

internal sealed record SignInHostOptions
{
    public string Environment { get; init; } = "Development";

    public string ApiAddress { get; init; } = "http://localhost:5080";

    public string ApiAudience { get; init; } = "example-api";

    public RSA? SigningKey { get; init; }

    /// <summary>A log setting to turn up as far as it goes.</summary>
    public string? TraceSetting { get; init; }
}
