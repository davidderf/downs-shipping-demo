using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Downs.Testing;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;
using Xunit;

namespace Downs.Database.Config.Tests.Integration;

public sealed class OldSignInRecordsTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    private static readonly TimeSpan Past14Days = TimeSpan.FromDays(14) + TimeSpan.FromHours(1);
    private static readonly TimeSpan Within14Days = TimeSpan.FromDays(14) - TimeSpan.FromHours(1);
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Delete_RemovesOnlySessionsThatEndedOver14DaysAgo()
    {
        await using var database = await ConfiguredDatabase.CreateAsync(sqlServer);
        var user = CreateUser();
        Session[] expectedToStay =
        [
            CreateSession(user, renewed: TimeSpan.Zero),
            CreateSession(user, renewed: Within14Days),
            CreateSession(user, renewed: Past14Days, ended: Within14Days),
        ];
        await SaveAsync(
            database,
            [
                user,
                .. expectedToStay,
                CreateSession(user, renewed: Past14Days),
                CreateSession(user, renewed: Past14Days, ended: Past14Days),
            ]
        );

        await DeleteAsync(database);

        await database.RunAsync<UsersDbContext>(async context =>
        {
            Assert.Equal(
                expectedToStay.Select(session => session.Id).Order(),
                (
                    await context
                        .Sessions.Select(session => session.Id)
                        .ToListAsync(CancellationToken)
                ).Order()
            );
            Assert.Equal(1, await context.Users.CountAsync(CancellationToken));
        });
    }

    [Fact]
    public async Task Delete_RemovesOnlyTokensAndTheirSignInsFromOver14DaysAgo()
    {
        await using var database = await ConfiguredDatabase.CreateAsync(sqlServer);
        var oldSignIn = CreateAuthorization(Past14Days);
        var recentSignIn = CreateAuthorization(Within14Days);
        var recentToken = CreateToken(recentSignIn, Within14Days);
        await SaveAsync(
            database,
            [
                oldSignIn,
                CreateToken(oldSignIn, Past14Days),
                CreateToken(oldSignIn, Past14Days, status: "redeemed"),
                recentSignIn,
                recentToken,
            ]
        );

        await DeleteAsync(database);

        await database.RunAsync<UsersDbContext>(async context =>
        {
            Assert.Equal(
                [recentToken.Id],
                await context
                    .Set<OpenIddictEntityFrameworkCoreToken<Guid>>()
                    .Select(token => token.Id)
                    .ToListAsync(CancellationToken)
            );
            Assert.Equal(
                [recentSignIn.Id],
                await context
                    .Set<OpenIddictEntityFrameworkCoreAuthorization<Guid>>()
                    .Select(authorization => authorization.Id)
                    .ToListAsync(CancellationToken)
            );
        });
    }

    private static Task DeleteAsync(ConfiguredDatabase database) =>
        database.RunAsync<OldSignInRecords>(records => records.DeleteAsync(CancellationToken));

    private static Task SaveAsync(ConfiguredDatabase database, object[] records) =>
        database.RunAsync<UsersDbContext>(async context =>
        {
            context.AddRange(records);
            await context.SaveChangesAsync(CancellationToken);
        });

    private static User CreateUser() =>
        new()
        {
            Id = Guid.NewGuid(),
            UserName = "pat.example",
            FirstName = "Pat",
            LastName = "Example",
        };

    private static Session CreateSession(User user, TimeSpan renewed, TimeSpan? ended = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PasswordEnteredAt = Now - renewed,
            LastRenewedAt = Now - renewed,
            EndedAt = Now - ended,
            SecurityStamp = "example",
        };

    private static OpenIddictEntityFrameworkCoreAuthorization<Guid> CreateAuthorization(
        TimeSpan age
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            CreationDate = (Now - age).UtcDateTime,
            Status = "valid",
            Type = "ad-hoc",
        };

    private static OpenIddictEntityFrameworkCoreToken<Guid> CreateToken(
        OpenIddictEntityFrameworkCoreAuthorization<Guid> signIn,
        TimeSpan age,
        string status = "valid"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Authorization = signIn,
            CreationDate = (Now - age).UtcDateTime,
            ExpirationDate = (Now - age).AddMinutes(30).UtcDateTime,
            Status = status,
            Type = "refresh_token",
        };
}
