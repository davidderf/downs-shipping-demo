using Downs.Modules.Users.Database;
using Downs.Modules.Users.Extensions;
using Downs.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Downs.Modules.Users.Tests.Integration;

/// <summary>The module as an app runs it, with its own new database and a clock tests control.</summary>
internal sealed class UsersModuleHost : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    private UsersModuleHost(string connectionString, Action<IServiceCollection>? configure)
    {
        var services = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs))
            .AddSingleton<TimeProvider>(Clock)
            .AddUsersModule(connectionString);
        configure?.Invoke(services);
        _services = services.BuildServiceProvider(validateScopes: true);
    }

    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public CapturingLoggerProvider Logs { get; } = new();

    public static async Task<UsersModuleHost> StartAsync(
        SqlServerFixture sqlServer,
        Action<IServiceCollection>? configure = null
    )
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();
        // Read before the connection opens, because an open one hides its password
        var host = new UsersModuleHost(connection.ConnectionString, configure);
        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        return host;
    }

    /// <summary>Runs one request's worth of work with its own instance of the service.</summary>
    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> work)
        where TService : notnull
    {
        await using var scope = _services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public void AssertLogsNeverMention(params string[] privateValues)
    {
        Assert.Contains(Logs.Entries, entry => entry.Level == LogLevel.Debug);
        foreach (var value in privateValues)
        {
            Assert.DoesNotContain(Logs.Entries, entry =>
                entry.Message.Contains(value, StringComparison.OrdinalIgnoreCase)
            );
        }
    }

    public async ValueTask DisposeAsync() => await _services.DisposeAsync();
}
