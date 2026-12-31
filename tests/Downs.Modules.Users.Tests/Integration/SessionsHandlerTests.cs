using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Downs.Modules.Users.Handlers;
using Downs.Modules.Users.Models;
using Downs.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Downs.Modules.Users.Tests.Integration;

public sealed class SessionsHandlerTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    private const string Password = "correct horse battery";
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Renew_NewSession_ReturnsWhoseItIs()
    {
        await using var host = await StartWithPatAsync();
        var signedInAt = host.Clock.GetUtcNow();
        var user = await CheckPasswordAsync(host);
        var sessionId = await StartSessionAsync(host, user);
        host.Clock.Advance(TimeSpan.FromMinutes(5));

        var session = await RenewAsync(host, sessionId);

        Assert.Equal(
            new ActiveSession(sessionId, user.UserId, "Pat", "Example", signedInAt),
            session
        );
        host.AssertLogsNeverMention("pat.example", "Example", Password, user.SecurityStamp);
    }

    [Fact]
    public async Task Renew_ThirtyMinutesAfterTheLastRenewal_IsRefused()
    {
        await using var host = await StartWithPatAsync();
        var sessionId = await StartSessionAsync(host);

        host.Clock.Advance(TimeSpan.FromMinutes(30) - OneSecond);
        Assert.NotNull(await RenewAsync(host, sessionId));
        host.Clock.Advance(TimeSpan.FromMinutes(30) - OneSecond);
        Assert.NotNull(await RenewAsync(host, sessionId));
        host.Clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Null(await RenewAsync(host, sessionId));
    }

    [Fact]
    public async Task Renew_EightHoursAfterThePassword_IsRefusedHoweverActive()
    {
        await using var host = await StartWithPatAsync();
        var sessionId = await StartSessionAsync(host);

        for (var quarterHours = 1; quarterHours < 8 * 4; quarterHours++)
        {
            host.Clock.Advance(TimeSpan.FromMinutes(15));
            Assert.NotNull(await RenewAsync(host, sessionId));
        }

        host.Clock.Advance(TimeSpan.FromMinutes(15) - OneSecond);
        Assert.NotNull(await RenewAsync(host, sessionId));
        host.Clock.Advance(OneSecond);
        Assert.Null(await RenewAsync(host, sessionId));
    }

    [Fact]
    public async Task Renew_AfterItEnded_IsRefused()
    {
        await using var host = await StartWithPatAsync();
        var endedSession = await StartSessionAsync(host);
        var otherSession = await StartSessionAsync(host);

        await EndAsync(host, endedSession);

        Assert.Null(await RenewAsync(host, endedSession));
        Assert.NotNull(await RenewAsync(host, otherSession));
    }

    [Fact]
    public async Task Renew_AfterANewPassword_IsRefused()
    {
        await using var host = await StartWithPatAsync();
        var sessionId = await StartSessionAsync(host);

        await SetPasswordAsync(host);

        Assert.Null(await RenewAsync(host, sessionId));
    }

    [Fact]
    public async Task Renew_PasswordChangedWhileSigningIn_IsRefused()
    {
        await using var host = await StartWithPatAsync();
        var user = await CheckPasswordAsync(host);

        await SetPasswordAsync(host);
        var sessionId = await StartSessionAsync(host, user);

        Assert.Null(await RenewAsync(host, sessionId));
    }

    [Fact]
    public async Task Renew_UnknownSession_IsRefused()
    {
        await using var host = await StartWithPatAsync();

        Assert.Null(await RenewAsync(host, Guid.NewGuid()));
    }

    [Fact]
    public async Task Renew_WhileItEnds_NeverBringsItBack()
    {
        await using var host = await StartWithPatAsync();
        var user = await CheckPasswordAsync(host);

        for (var i = 0; i < 50; i++)
        {
            var sessionId = await StartSessionAsync(host, user);
            await Task.WhenAll(
                Task.Run(() => RenewAsync(host, sessionId)),
                Task.Run(() => EndAsync(host, sessionId))
            );
            Assert.Null(await RenewAsync(host, sessionId));
        }
    }

    [Fact]
    public async Task End_TwiceOrUnknown_KeepsTheFirstTime()
    {
        await using var host = await StartWithPatAsync();
        var sessionId = await StartSessionAsync(host);
        var endedAt = host.Clock.GetUtcNow();
        await EndAsync(host, sessionId);
        host.Clock.Advance(TimeSpan.FromMinutes(1));

        await EndAsync(host, sessionId);
        await EndAsync(host, Guid.NewGuid());

        var session = await host.RunAsync<UsersDbContext, Session>(context =>
            context.Sessions.SingleAsync(CancellationToken)
        );
        Assert.Equal(endedAt, session.EndedAt);
    }

    private async Task<UsersModuleHost> StartWithPatAsync()
    {
        var host = await UsersModuleHost.StartAsync(sqlServer);
        var result = await host.RunAsync<AccountsHandler, CreateAccountResult>(handler =>
            handler.CreateAsync(new("pat.example", "Pat", "Example", Password))
        );
        Assert.NotNull(result.UserId);
        return host;
    }

    private static async Task<CheckedUser> CheckPasswordAsync(UsersModuleHost host)
    {
        var user = await host.RunAsync<PasswordCheckHandler, CheckedUser?>(handler =>
            handler.CheckAsync("pat.example", Password)
        );
        Assert.NotNull(user);
        return user;
    }

    private static async Task SetPasswordAsync(UsersModuleHost host) =>
        Assert.True(
            await host.RunAsync<AccountsHandler, bool>(handler =>
                handler.SetPasswordAsync("pat.example", "a new long password")
            )
        );

    private static async Task<Guid> StartSessionAsync(UsersModuleHost host) =>
        await StartSessionAsync(host, await CheckPasswordAsync(host));

    private static Task<Guid> StartSessionAsync(UsersModuleHost host, CheckedUser user) =>
        host.RunAsync<SessionsHandler, Guid>(handler =>
            handler.StartAsync(user, CancellationToken)
        );

    private static Task<ActiveSession?> RenewAsync(UsersModuleHost host, Guid sessionId) =>
        host.RunAsync<SessionsHandler, ActiveSession?>(handler =>
            handler.RenewAsync(sessionId, CancellationToken)
        );

    private static Task<bool> EndAsync(UsersModuleHost host, Guid sessionId) =>
        host.RunAsync<SessionsHandler, bool>(async handler =>
        {
            await handler.EndAsync(sessionId, CancellationToken);
            return true;
        });
}
