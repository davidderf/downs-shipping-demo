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

public sealed class PasswordCheckHandlerTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    private const string Password = "correct horse battery";
    private const string WrongPassword = "wrong horse battery";

    [Theory]
    [InlineData("pat.example")]
    [InlineData("Pat.Example")]
    [InlineData(" pat.example ")]
    public async Task Check_CorrectPassword_ReturnsTheUser(string username)
    {
        await using var host = await StartWithPatAsync();

        var user = await CheckAsync(host, Password, username);

        var stored = await ReadPatAsync(host);
        Assert.Equal(new CheckedUser(stored.Id, stored.SecurityStamp!), user);
    }

    [Fact]
    public async Task Check_PasswordWithSpacesAtTheEnds_IsExact()
    {
        await using var host = await StartWithPatAsync(" spaces at the ends ");

        Assert.NotNull(await CheckAsync(host, " spaces at the ends "));
        Assert.Null(await CheckAsync(host, "spaces at the ends"));
    }

    [Theory]
    [InlineData("pat.example", WrongPassword)]
    [InlineData("nobody.example", Password)]
    [InlineData(null, Password)]
    [InlineData("", Password)]
    [InlineData("pat.example", null)]
    [InlineData("pat.example", "")]
    public async Task Check_WrongUnknownOrEmpty_ReturnsNull(string? username, string? password)
    {
        await using var host = await StartWithPatAsync();

        Assert.Null(await CheckAsync(host, password, username));
    }

    [Fact]
    public async Task Check_FiveWrong_LocksFor15Minutes()
    {
        await using var host = await StartWithPatAsync();

        await EnterWrongPasswordsAsync(host, 5);

        Assert.Null(await CheckAsync(host, Password));
        await LetLockTimePassAsync(host, TimeSpan.FromMinutes(14.5));
        Assert.Null(await CheckAsync(host, Password));
        await LetLockTimePassAsync(host, TimeSpan.FromMinutes(0.5));
        Assert.NotNull(await CheckAsync(host, Password));
    }

    [Fact]
    public async Task Check_WrongPasswordsWhileLocked_DoNotLockForLonger()
    {
        await using var host = await StartWithPatAsync();
        await EnterWrongPasswordsAsync(host, 5);

        await LetLockTimePassAsync(host, TimeSpan.FromMinutes(10));
        await EnterWrongPasswordsAsync(host, 5);
        await LetLockTimePassAsync(host, TimeSpan.FromMinutes(5));

        Assert.NotNull(await CheckAsync(host, Password));
    }

    [Fact]
    public async Task Check_FourWrongThenCorrect_RestartsCount()
    {
        await using var host = await StartWithPatAsync();

        await EnterWrongPasswordsAsync(host, 4);
        Assert.NotNull(await CheckAsync(host, Password));
        await EnterWrongPasswordsAsync(host, 4);

        Assert.NotNull(await CheckAsync(host, Password));
    }

    [Fact]
    public async Task Check_WrongPasswordsTogether_AllCount()
    {
        await using var host = await StartWithPatAsync();

        await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => Task.Run(() => CheckAsync(host, WrongPassword)))
        );

        Assert.Null(await CheckAsync(host, Password));
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Theory]
    [InlineData(Password)]
    [InlineData(WrongPassword)]
    public async Task Check_AccountNeverStopsChanging_FailsAndAcceptsNobody(string password)
    {
        var changes = new AccountAlwaysChanging();
        await using var host = await StartWithPatAsync(configure: services =>
            services.AddSingleton<IUserValidator<User>>(changes)
        );
        // Without a wrong password first, a correct one has nothing to save
        await EnterWrongPasswordsAsync(host, 1);
        changes.IsOn = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => CheckAsync(host, password));

        Assert.Equal(10, changes.FailedSaves);
    }

    [Theory]
    [InlineData("pat.example", false)]
    [InlineData("pat.example", true)]
    [InlineData("nobody.example", false)]
    public async Task Check_Refused_DoesTheSameHashing(string username, bool isLocked)
    {
        var hasher = new CountingPasswordHasher();
        await using var host = await StartWithPatAsync(configure: services =>
            services.AddSingleton<IPasswordHasher<User>>(hasher)
        );
        await EnterWrongPasswordsAsync(host, isLocked ? 5 : 0);
        hasher.CheckCount = 0;

        Assert.Null(await CheckAsync(host, WrongPassword, username));

        // Hashing takes most of the time, so more or less of it would show which case it was
        Assert.Equal(1, hasher.CheckCount);
    }

    [Fact]
    public async Task Check_AccountLocksWhileACorrectPasswordIsChecked_ReturnsNull()
    {
        UsersModuleHost? host = null;
        var otherRequests = new RunOnceDuringPasswordCheck(() =>
            EnterWrongPasswordsAsync(host!, 5)
        );
        host = await StartWithPatAsync(configure: services =>
            services.AddSingleton<IPasswordHasher<User>>(otherRequests)
        );
        await using var disposeHost = host;

        Assert.Null(await CheckAsync(host, Password));
    }

    [Fact]
    public async Task Check_PasswordChangesWhileTheOldOneIsChecked_ReturnsNull()
    {
        UsersModuleHost? host = null;
        var otherRequest = new RunOnceDuringPasswordCheck(() =>
            host!.RunAsync<AccountsHandler, bool>(handler =>
                handler.SetPasswordAsync("pat.example", "a new long password")
            )
        );
        host = await StartWithPatAsync(configure: services =>
            services.AddSingleton<IPasswordHasher<User>>(otherRequest)
        );
        await using var disposeHost = host;

        Assert.Null(await CheckAsync(host, Password));
        Assert.NotNull(await CheckAsync(host, "a new long password"));
    }

    [Fact]
    public async Task Check_AccountLocks_LogsOneWarningWithTheId()
    {
        await using var host = await StartWithPatAsync();
        var user = await ReadPatAsync(host);

        await EnterWrongPasswordsAsync(host, 6);
        await CheckAsync(host, Password, "nobody.example");

        var warning = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains(user.Id.ToString(), warning.Message);
        host.AssertLogsNeverMention(
            "pat.example",
            "nobody.example",
            "Example",
            Password,
            WrongPassword
        );
    }

    private async Task<UsersModuleHost> StartWithPatAsync(
        string password = Password,
        Action<IServiceCollection>? configure = null
    )
    {
        var host = await UsersModuleHost.StartAsync(sqlServer, configure);
        var result = await host.RunAsync<AccountsHandler, CreateAccountResult>(handler =>
            handler.CreateAsync(new("pat.example", "Pat", "Example", password))
        );
        Assert.NotNull(result.UserId);
        return host;
    }

    private static Task<CheckedUser?> CheckAsync(
        UsersModuleHost host,
        string? password,
        string? username = "pat.example"
    ) =>
        host.RunAsync<PasswordCheckHandler, CheckedUser?>(handler =>
            handler.CheckAsync(username, password)
        );

    private static async Task EnterWrongPasswordsAsync(UsersModuleHost host, int times)
    {
        for (var i = 0; i < times; i++)
        {
            Assert.Null(await CheckAsync(host, WrongPassword));
        }
    }

    // Identity reads the computer's clock, so the stored time moves instead
    private static Task<int> LetLockTimePassAsync(UsersModuleHost host, TimeSpan time) =>
        host.RunAsync<UsersDbContext, int>(context =>
            context.Users.ExecuteUpdateAsync(
                users =>
                    users.SetProperty(
                        user => user.LockoutEnd,
                        user => user.LockoutEnd!.Value.AddSeconds(-time.TotalSeconds)
                    ),
                TestContext.Current.CancellationToken
            )
        );

    private static Task<User> ReadPatAsync(UsersModuleHost host) =>
        host.RunAsync<UsersDbContext, User>(context =>
            context.Users.SingleAsync(TestContext.Current.CancellationToken)
        );

    private sealed class CountingPasswordHasher : PasswordHasher<User>
    {
        public int CheckCount { get; set; }

        public override PasswordVerificationResult VerifyHashedPassword(
            User user,
            string hashedPassword,
            string providedPassword
        )
        {
            CheckCount++;
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }

    /// <summary>Lets other requests finish while the first password is being checked.</summary>
    private sealed class RunOnceDuringPasswordCheck(Func<Task> work) : PasswordHasher<User>
    {
        private bool _hasRun;

        public override PasswordVerificationResult VerifyHashedPassword(
            User user,
            string hashedPassword,
            string providedPassword
        )
        {
            if (!_hasRun)
            {
                _hasRun = true;
                Task.Run(work).GetAwaiter().GetResult();
            }

            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
