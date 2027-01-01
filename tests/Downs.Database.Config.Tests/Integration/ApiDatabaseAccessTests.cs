using Downs.Modules.Users.Database;
using Downs.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Downs.Database.Config.Tests.Integration;

/// <summary>
/// SQL Server in Docker has no Entra, so these tests use a database user without a sign-in.
/// </summary>
public sealed class ApiDatabaseAccessTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    private const string UserName = "example-api-id";
    private const string HostileUserName = "api]'; DROP TABLE users.AspNetUsers; --";

    private const string InsertUser = """
        INSERT INTO users.AspNetUsers
            (Id, Email, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled,
             AccessFailedCount, FirstName, LastName)
        VALUES (NEWID(), 'pat@example.com', 0, 0, 0, 0, 0, 'Pat', 'Example')
        """;

    private static readonly string[] ApiRoles = ["db_datareader", "db_datawriter"];

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SetRoles_ApiUser_CanReadAndChangeData()
    {
        await using var connection = await CreateMigratedDatabaseAsync(UserName);
        await ApiDatabaseAccess.SetRolesAsync(connection, UserName, CancellationToken);

        await ActAsAsync(connection, UserName);

        Assert.Equal(1, await ExecuteAsync(connection, InsertUser));
        Assert.Equal(
            "pat@example.com",
            Assert.Single(await ReadAsync(connection, "SELECT Email FROM users.AspNetUsers"))
        );
        Assert.Equal(
            1,
            await ExecuteAsync(connection, "UPDATE users.AspNetUsers SET AccessFailedCount = 1")
        );
        Assert.Equal(1, await ExecuteAsync(connection, "DELETE FROM users.AspNetUsers"));
    }

    [Theory]
    [InlineData("CREATE TABLE users.Extra (Id int)", 262)]
    [InlineData("ALTER TABLE users.AspNetUsers ADD Extra int", 1088)]
    [InlineData("DROP TABLE users.AspNetUserTokens", 3701)]
    public async Task SetRoles_ApiUser_CannotChangeTables(string statement, int sqlErrorNumber)
    {
        await using var connection = await CreateMigratedDatabaseAsync(UserName);
        await ApiDatabaseAccess.SetRolesAsync(connection, UserName, CancellationToken);

        await ActAsAsync(connection, UserName);

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            ExecuteAsync(connection, statement)
        );
        Assert.Equal(sqlErrorNumber, error.Number);
    }

    [Fact]
    public async Task SetRoles_UserWithAnExtraRole_LeavesOnlyTheTwoRoles()
    {
        await using var connection = await CreateMigratedDatabaseAsync(UserName);
        await ExecuteAsync(connection, $"ALTER ROLE db_owner ADD MEMBER [{UserName}]");

        await ApiDatabaseAccess.SetRolesAsync(connection, UserName, CancellationToken);
        Assert.Equal(ApiRoles, await ReadRolesAsync(connection));

        await ApiDatabaseAccess.SetRolesAsync(connection, UserName, CancellationToken);
        Assert.Equal(ApiRoles, await ReadRolesAsync(connection));
    }

    [Fact]
    public async Task SetRoles_HostileUserName_IsOnlyAName()
    {
        await using var connection = await CreateMigratedDatabaseAsync(HostileUserName);

        await ApiDatabaseAccess.SetRolesAsync(connection, HostileUserName, CancellationToken);

        Assert.Equal(ApiRoles, await ReadRolesAsync(connection));
        Assert.Empty(await ReadAsync(connection, "SELECT Email FROM users.AspNetUsers"));
    }

    // Docker refuses to create an Entra user, which shows that a failure keeps the old user
    [Theory]
    [InlineData(UserName)]
    [InlineData(HostileUserName)]
    public async Task EnsureUser_NewUserCannotBeCreated_KeepsTheOldOne(string userName)
    {
        await using var connection = await CreateMigratedDatabaseAsync(userName);

        await Assert.ThrowsAsync<SqlException>(() =>
            ApiDatabaseAccess.EnsureUserAsync(
                connection,
                userName,
                Guid.NewGuid(),
                CancellationToken
            )
        );

        Assert.Equal(userName, Assert.Single(await ReadUsersAsync(connection)));
        Assert.Empty(await ReadAsync(connection, "SELECT Email FROM users.AspNetUsers"));
    }

    private async Task<SqlConnection> CreateMigratedDatabaseAsync(string userName)
    {
        var connection = await sqlServer.ConnectToNewDatabaseAsync();
        await connection.OpenAsync(CancellationToken);
        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        await context.Database.MigrateAsync(CancellationToken);
        await ExecuteAsync(
            connection,
            $"CREATE USER [{userName.Replace("]", "]]")}] WITHOUT LOGIN"
        );
        return connection;
    }

    private static Task ActAsAsync(SqlConnection connection, string userName) =>
        ExecuteAsync(connection, $"EXECUTE AS USER = '{userName}'");

    private static Task<List<string>> ReadUsersAsync(SqlConnection connection) =>
        ReadAsync(
            connection,
            "SELECT name FROM sys.database_principals WHERE type = 'S' AND principal_id > 4"
        );

    // The database has one user of our own, so these are its roles
    private static Task<List<string>> ReadRolesAsync(SqlConnection connection) =>
        ReadAsync(
            connection,
            """
            SELECT USER_NAME(role_principal_id) FROM sys.database_role_members
            WHERE member_principal_id > 4 ORDER BY 1
            """
        );

    private static async Task<int> ExecuteAsync(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        return await command.ExecuteNonQueryAsync(CancellationToken);
    }

    private static async Task<List<string>> ReadAsync(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(CancellationToken);
        var values = new List<string>();
        while (await reader.ReadAsync(CancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }
}
