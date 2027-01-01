using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Downs.Modules.Users.Handlers;
using Downs.Modules.Users.Models;
using Downs.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.Modules.Users.Tests.Integration;

public sealed class AccountsHandlerTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    private const string Password = "correct horse battery";
    private static readonly NewAccount Pat = new("pat.example", "Pat", "Example", Password);

    [Fact]
    public async Task Create_ValidAccount_StoresItWithAHashedPassword()
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);

        var result = await CreateAsync(host, Pat);

        var user = Assert.Single(await ReadUsersAsync(host));
        Assert.Equal(result.UserId, user.Id);
        Assert.False(result.IsUsernameTaken);
        Assert.Empty(result.Problems);
        Assert.Equal(
            ("pat.example", "Pat", "Example"),
            (user.UserName, user.FirstName, user.LastName)
        );
        Assert.DoesNotContain(Password, user.PasswordHash);
        Assert.True(await HasPasswordAsync(host, Password));
    }

    [Fact]
    public async Task Create_AccentedName_IsStoredUnchanged()
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);

        await CreateAsync(host, Pat with { FirstName = "Zoë", LastName = "O'Example 山田" });

        var user = Assert.Single(await ReadUsersAsync(host));
        Assert.Equal(("Zoë", "O'Example 山田"), (user.FirstName, user.LastName));
    }

    [Fact]
    public async Task Create_SpacesAroundTheUsername_AreRemoved()
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);

        await CreateAsync(host, Pat with { Username = " pat.example " });

        Assert.Equal("pat.example", Assert.Single(await ReadUsersAsync(host)).UserName);
    }

    [Fact]
    public async Task Create_UsernameInAnotherCase_IsTaken()
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);
        await CreateAsync(host, Pat);

        var result = await CreateAsync(
            host,
            new("PAT.EXAMPLE", "Other", "Person", "another long password")
        );

        Assert.Null(result.UserId);
        Assert.True(result.IsUsernameTaken);
        Assert.Equal("Pat", Assert.Single(await ReadUsersAsync(host)).FirstName);
        Assert.True(await HasPasswordAsync(host, Password));
    }

    [Fact]
    public async Task Create_UsernameTakenAfterTheCheck_IsTaken()
    {
        UsersModuleHost? host = null;
        var otherRequest = new RunOnceAfterUsernameCheck(() => CreateAsync(host!, Pat));
        host = await UsersModuleHost.StartAsync(sqlServer, services =>
            services.AddSingleton<IUserValidator<User>>(otherRequest)
        );
        await using var disposeHost = host;

        var result = await CreateAsync(host, Pat with { FirstName = "Other" });

        Assert.Null(result.UserId);
        Assert.True(result.IsUsernameTaken);
        Assert.Equal("Pat", Assert.Single(await ReadUsersAsync(host)).FirstName);
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        AssertNothingPrivateLogged(host);
    }

    public static TheoryData<NewAccount, string> InvalidAccounts() =>
        new()
        {
            { Pat with { Username = null }, "username" },
            { Pat with { Username = " " }, "username" },
            { Pat with { Username = "pat@example.com" }, "username" },
            { Pat with { Username = "pat example" }, "username" },
            { Pat with { Username = "pat\n.example" }, "username" },
            { Pat with { Username = new string('p', 51) }, "username" },
            { Pat with { FirstName = null }, "firstName" },
            { Pat with { FirstName = " " }, "firstName" },
            { Pat with { FirstName = new string('p', 101) }, "firstName" },
            { Pat with { LastName = null }, "lastName" },
            { Pat with { LastName = " " }, "lastName" },
            { Pat with { LastName = new string('p', 101) }, "lastName" },
            { Pat with { Password = null }, "password" },
            { Pat with { Password = new string('p', 11) }, "password" },
            { Pat with { Password = new string('p', 129) }, "password" },
        };

    [Theory]
    [MemberData(nameof(InvalidAccounts), DisableDiscoveryEnumeration = true)]
    public async Task Create_InvalidValue_NamesTheProblem(NewAccount account, string field)
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);

        var result = await CreateAsync(host, account);

        Assert.Null(result.UserId);
        Assert.False(result.IsUsernameTaken);
        var problem = Assert.Single(result.Problems);
        Assert.Equal(field, problem.Key);
        Assert.NotEmpty(Assert.Single(problem.Value));
        Assert.Empty(await ReadUsersAsync(host));
    }

    [Fact]
    public async Task Create_SeveralInvalidValues_NamesThemAll()
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);

        var result = await CreateAsync(host, new(null, null, null, null));

        Assert.Equal(
            ["firstName", "lastName", "password", "username"],
            result.Problems.Keys.Order(StringComparer.Ordinal)
        );
    }

    [Theory]
    [InlineData(12)]
    [InlineData(128)]
    public async Task Create_PasswordOfOnlyOneLetter_IsAccepted(int length)
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);
        var password = new string('p', length);

        var result = await CreateAsync(host, Pat with { Password = password });

        Assert.NotNull(result.UserId);
        Assert.True(await HasPasswordAsync(host, password));
    }

    [Fact]
    public async Task SetPassword_LockedAccount_UnlocksIt()
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);
        await CreateAsync(host, Pat);
        var before = Assert.Single(await ReadUsersAsync(host));
        await host.RunAsync<UsersDbContext, int>(context =>
            context.Users.ExecuteUpdateAsync(
                users =>
                    users
                        .SetProperty(user => user.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(10))
                        .SetProperty(user => user.AccessFailedCount, 4),
                TestContext.Current.CancellationToken
            )
        );

        var wasSet = await SetPasswordAsync(host, " PAT.example ", "a new long password");

        Assert.True(wasSet);
        Assert.True(await HasPasswordAsync(host, "a new long password"));
        Assert.False(await HasPasswordAsync(host, Password));
        var after = Assert.Single(await ReadUsersAsync(host));
        Assert.Null(after.LockoutEnd);
        Assert.Equal(0, after.AccessFailedCount);
        Assert.NotEqual(before.SecurityStamp, after.SecurityStamp);
        AssertNothingPrivateLogged(host);
    }

    // Wrong passwords change the account too, so they must not be able to block a new password
    [Fact]
    public async Task SetPassword_AccountChangesAtTheSameMoment_StillSetsIt()
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);
        await CreateAsync(host, Pat);

        var results = await Task.WhenAll(
            Enumerable
                .Range(0, 5)
                .Select(_ =>
                    Task.Run(() => SetPasswordAsync(host, "pat.example", "a new long password"))
                )
        );

        Assert.All(results, Assert.True);
        Assert.True(await HasPasswordAsync(host, "a new long password"));
    }

    [Fact]
    public async Task SetPassword_AccountNeverStopsChanging_FailsAndKeepsTheOldPassword()
    {
        var changes = new AccountAlwaysChanging();
        await using var host = await UsersModuleHost.StartAsync(sqlServer, services =>
            services.AddSingleton<IUserValidator<User>>(changes)
        );
        await CreateAsync(host, Pat);
        changes.IsOn = true;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SetPasswordAsync(host, "pat.example", "a new long password")
        );

        Assert.Equal("Identity could not set a password: ConcurrencyFailure", exception.Message);
        Assert.True(await HasPasswordAsync(host, Password));
    }

    [Theory]
    [InlineData("nobody.example", "a new long password")]
    [InlineData(null, "a new long password")]
    [InlineData("pat.example", "elevenchars")]
    [InlineData("pat.example", null)]
    public async Task SetPassword_UnknownUsernameOrBadPassword_IsFalse(
        string? username,
        string? password
    )
    {
        await using var host = await UsersModuleHost.StartAsync(sqlServer);
        await CreateAsync(host, Pat);
        var before = Assert.Single(await ReadUsersAsync(host));

        Assert.False(await SetPasswordAsync(host, username, password));

        var after = Assert.Single(await ReadUsersAsync(host));
        Assert.Equal(before.PasswordHash, after.PasswordHash);
        Assert.Equal(before.SecurityStamp, after.SecurityStamp);
    }

    private static Task<CreateAccountResult> CreateAsync(
        UsersModuleHost host,
        NewAccount account
    ) =>
        host.RunAsync<AccountsHandler, CreateAccountResult>(handler =>
            handler.CreateAsync(account)
        );

    private static Task<bool> SetPasswordAsync(
        UsersModuleHost host,
        string? username,
        string? password
    ) =>
        host.RunAsync<AccountsHandler, bool>(handler =>
            handler.SetPasswordAsync(username, password)
        );

    private static Task<List<User>> ReadUsersAsync(UsersModuleHost host) =>
        host.RunAsync<UsersDbContext, List<User>>(context =>
            context.Users.ToListAsync(TestContext.Current.CancellationToken)
        );

    private static async Task<bool> HasPasswordAsync(UsersModuleHost host, string password)
    {
        var user = Assert.Single(await ReadUsersAsync(host));
        var result = new PasswordHasher<User>().VerifyHashedPassword(
            user,
            user.PasswordHash!,
            password
        );
        return result == PasswordVerificationResult.Success;
    }

    private static void AssertNothingPrivateLogged(UsersModuleHost host) =>
        host.AssertLogsNeverMention("pat.example", "Example", Password, "a new long password");

    // Identity runs added validators after its own, which checks that the username is free
    private sealed class RunOnceAfterUsernameCheck(Func<Task> work) : IUserValidator<User>
    {
        private bool _hasRun;

        public async Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user)
        {
            if (!_hasRun)
            {
                _hasRun = true;
                await work();
            }

            return IdentityResult.Success;
        }
    }
}
