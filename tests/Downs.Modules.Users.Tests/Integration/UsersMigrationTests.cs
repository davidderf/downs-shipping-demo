using Downs.Modules.Users.Database;
using Downs.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Downs.Modules.Users.Tests.Integration;

public sealed class UsersMigrationTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    private static readonly string[] ExpectedTables =
    [
        "users.AspNetUserClaims",
        "users.AspNetUserLogins",
        "users.AspNetUserTokens",
        "users.AspNetUsers",
        "users.__EFMigrationsHistory",
    ];

    [Fact]
    public async Task Migrate_EmptyDatabase_CreatesUserTables()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();

        await MigrateAsync(connection);

        Assert.Equal(ExpectedTables, await ReadTableNamesAsync(connection));
    }

    [Fact]
    public async Task Migrate_EmptyDatabase_AddsNoRows()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();

        await MigrateAsync(connection);

        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        var cancellationToken = TestContext.Current.CancellationToken;
        Assert.Empty(await context.Users.ToListAsync(cancellationToken));
        Assert.Empty(await context.UserClaims.ToListAsync(cancellationToken));
        Assert.Empty(await context.UserLogins.ToListAsync(cancellationToken));
        Assert.Empty(await context.UserTokens.ToListAsync(cancellationToken));
    }

    [Fact]
    public async Task Migrate_Twice_ChangesNothing()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();

        await MigrateAsync(connection);
        await MigrateAsync(connection);

        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        Assert.Single(
            await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)
        );
        Assert.Equal(ExpectedTables, await ReadTableNamesAsync(connection));
    }

    [Fact]
    public async Task Model_HasNoUnsavedChanges()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();
        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));

        Assert.False(context.Database.HasPendingModelChanges());
    }

    private static async Task MigrateAsync(SqlConnection connection)
    {
        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<string>> ReadTableNamesAsync(SqlConnection connection)
    {
        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        var names = await context
            .Database.SqlQuery<string>(
                $"SELECT TABLE_SCHEMA + '.' + TABLE_NAME AS Value FROM INFORMATION_SCHEMA.TABLES"
            )
            .ToListAsync(TestContext.Current.CancellationToken);
        return [.. names.Order(StringComparer.Ordinal)];
    }
}
