using Downs.Testing;
using OpenIddict.Abstractions;
using Xunit;

namespace Downs.Database.Config.Tests.Integration;

public sealed class PortalClientRegistrationTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    [Fact]
    public async Task Register_AllowsOnlyWhatThePageNeeds()
    {
        await using var database = await ConfiguredDatabase.CreateAsync(sqlServer);

        await RegisterAsync(database, "https://portal.example.com");

        var client = await ReadOnlyClientAsync(database);
        Assert.Equal("operations-portal", client.ClientId);
        Assert.Equal("public", client.ClientType);
        Assert.Equal([new Uri("https://portal.example.com/")], client.RedirectUris);
        Assert.Equal([new Uri("https://portal.example.com/")], client.PostLogoutRedirectUris);
        Assert.Equal(
            [
                "ept:authorization",
                "ept:end_session",
                "ept:token",
                "gt:authorization_code",
                "gt:refresh_token",
                "rst:code",
            ],
            client.Permissions.Order()
        );
        Assert.Equal(["ft:pkce"], client.Requirements);
    }

    [Theory]
    [InlineData("https://portal.example.com")]
    [InlineData("https://new-portal.example.com")]
    public async Task Register_Again_LeavesOneClientWithTheLatestAddress(string latestOrigin)
    {
        await using var database = await ConfiguredDatabase.CreateAsync(sqlServer);
        await RegisterAsync(database, "https://portal.example.com");

        await RegisterAsync(database, latestOrigin);

        var client = await ReadOnlyClientAsync(database);
        Assert.Equal([new Uri($"{latestOrigin}/")], client.RedirectUris);
        Assert.Equal([new Uri($"{latestOrigin}/")], client.PostLogoutRedirectUris);
    }

    private static Task RegisterAsync(ConfiguredDatabase database, string origin) =>
        database.RunAsync<PortalClientRegistration>(registration =>
            registration.RegisterAsync(new Uri(origin), TestContext.Current.CancellationToken)
        );

    private static async Task<OpenIddictApplicationDescriptor> ReadOnlyClientAsync(
        ConfiguredDatabase database
    )
    {
        var clients = new List<OpenIddictApplicationDescriptor>();
        await database.RunAsync<IOpenIddictApplicationManager>(async manager =>
        {
            await foreach (
                var client in manager.ListAsync(
                    cancellationToken: TestContext.Current.CancellationToken
                )
            )
            {
                var descriptor = new OpenIddictApplicationDescriptor();
                await manager.PopulateAsync(
                    descriptor,
                    client,
                    TestContext.Current.CancellationToken
                );
                clients.Add(descriptor);
            }
        });
        return Assert.Single(clients);
    }
}
