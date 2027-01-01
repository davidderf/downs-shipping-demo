using Downs.Modules.Users.Database;
using Downs.Modules.Users.Extensions;
using Downs.Modules.Users.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using Xunit;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Downs.Testing;

/// <summary>A new database in which <see cref="SignInFlow"/>'s person can sign in.</summary>
public sealed class SignInDatabase
{
    private SignInDatabase(string connectionString) => ConnectionString = connectionString;

    public string ConnectionString { get; }

    public static async Task<SignInDatabase> CreateAsync(SqlServerFixture sqlServer)
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();
        // Read before the connection opens, because an open one hides its password
        var database = new SignInDatabase(connection.ConnectionString);
        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);

        await database.RunAsync<IOpenIddictApplicationManager>(async clients =>
            await clients.CreateAsync(
                new OpenIddictApplicationDescriptor
                {
                    ClientId = SignInFlow.ClientId,
                    ClientType = ClientTypes.Public,
                    RedirectUris = { SignInFlow.PortalAddress },
                    PostLogoutRedirectUris = { SignInFlow.PortalAddress },
                    Permissions =
                    {
                        Permissions.Endpoints.Authorization,
                        Permissions.Endpoints.Token,
                        Permissions.Endpoints.EndSession,
                        Permissions.GrantTypes.AuthorizationCode,
                        Permissions.GrantTypes.RefreshToken,
                        Permissions.ResponseTypes.Code,
                    },
                    Requirements = { Requirements.Features.ProofKeyForCodeExchange },
                },
                TestContext.Current.CancellationToken
            )
        );
        await database.RunAsync<AccountsHandler>(async accounts =>
        {
            var result = await accounts.CreateAsync(
                new(
                    SignInFlow.Username,
                    SignInFlow.FirstName,
                    SignInFlow.LastName,
                    SignInFlow.Password
                )
            );
            Assert.NotNull(result.UserId);
        });
        return database;
    }

    /// <summary>Uses the module directly, as if from another instance of the app.</summary>
    public async Task RunAsync<TService>(Func<TService, Task> work)
        where TService : notnull
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddUsersModule(ConnectionString)
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
