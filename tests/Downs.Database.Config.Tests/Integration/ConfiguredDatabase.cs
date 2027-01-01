using Downs.Modules.Users.Database;
using Downs.Modules.Users.Extensions;
using Downs.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Downs.Database.Config.Tests.Integration;

/// <summary>A database with its tables, and the services that work on it.</summary>
internal sealed class ConfiguredDatabase : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    private ConfiguredDatabase(string connectionString) =>
        _services = new ServiceCollection()
            .AddLogging()
            .AddUsersModule(connectionString)
            .AddScoped<PortalClientRegistration>()
            .AddScoped<OldSignInRecords>()
            .BuildServiceProvider();

    public static async Task<ConfiguredDatabase> CreateAsync(SqlServerFixture sqlServer)
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();
        var database = new ConfiguredDatabase(connection.ConnectionString);
        await database.RunAsync<UsersDbContext>(context =>
            context.Database.MigrateAsync(TestContext.Current.CancellationToken)
        );
        return database;
    }

    public async Task RunAsync<TService>(Func<TService, Task> work)
        where TService : notnull
    {
        await using var scope = _services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
