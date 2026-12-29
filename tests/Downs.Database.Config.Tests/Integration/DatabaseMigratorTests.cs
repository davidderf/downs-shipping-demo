using Downs.Modules.Users.Database;
using Downs.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Downs.Database.Config.Tests.Integration;

public sealed class DatabaseMigratorTests(SqlServerFixture sqlServer)
    : IClassFixture<SqlServerFixture>
{
    private readonly CapturingLogger<DatabaseMigrator> _logger = new();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrate_EmptyDatabase_CreatesTheTablesAndNamesTheMigration()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();

        await MigrateAsync(connection);

        Assert.Equal(1, await CountAsync(connection, "OBJECT_ID('users.AspNetUsers')"));
        Assert.Contains(_logger.Entries, entry => entry.Message.Contains("CreateUsers"));
    }

    [Fact]
    public async Task Migrate_SecondRun_SaysThereIsNothingNew()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();
        await MigrateAsync(connection);
        _logger.Entries.Clear();

        await MigrateAsync(connection);

        var (_, message) = Assert.Single(_logger.Entries);
        Assert.Contains("no new migrations", message);
    }

    [Fact]
    public async Task Migrate_TableAlreadyExists_FailsAndRecordsNoMigration()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();
        await connection.OpenAsync(CancellationToken);
        await ExecuteAsync(connection, "CREATE SCHEMA users");
        await ExecuteAsync(connection, "CREATE TABLE users.AspNetUsers (Id int)");

        await Assert.ThrowsAsync<SqlException>(() => MigrateAsync(connection));

        await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        Assert.Empty(await context.Database.GetAppliedMigrationsAsync(CancellationToken));
    }

    [Fact]
    public async Task Migrate_FailsInTheRunner_LogsTheSqlErrorNumber()
    {
        await using var connection = await sqlServer.ConnectToNewDatabaseAsync();
        await connection.OpenAsync(CancellationToken);
        await ExecuteAsync(connection, "CREATE SCHEMA users");
        await ExecuteAsync(connection, "CREATE TABLE users.AspNetUsers (Id int)");
        var logger = new CapturingLogger<DatabaseConfigRunner>();

        var exitCode = await new DatabaseConfigRunner(logger).RunAsync(
            [new ConfigStep("Apply migrations", _ => MigrateAsync(connection))],
            CancellationToken
        );

        Assert.Equal(1, exitCode);
        var (_, message) = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Contains("SqlException", message);
        Assert.Contains("SQL error 2714", message);
        Assert.Contains("DatabaseMigrator.cs:", message);
        Assert.DoesNotContain("AspNetUsers", message);
    }

    [Fact]
    public async Task Migrate_MissingDatabase_FailsAndDoesNotCreateIt()
    {
        await using var connection = sqlServer.ConnectTo("MissingDatabase");

        var error = await Assert.ThrowsAsync<SqlException>(() => MigrateAsync(connection));

        Assert.Equal(4060, DatabaseWaiter.FindSqlErrorNumber(error));
        await using var server = sqlServer.ConnectTo("master");
        await server.OpenAsync(CancellationToken);
        Assert.Equal(0, await CountAsync(server, "DB_ID('MissingDatabase')"));
    }

    private Task MigrateAsync(SqlConnection connection) =>
        new DatabaseMigrator(_logger).MigrateAsync(connection, CancellationToken);

    private static async Task ExecuteAsync(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken);
    }

    // 1 when the lookup finds something, 0 when it returns NULL
    private static async Task<int> CountAsync(SqlConnection connection, string lookup)
    {
        await using var command = new SqlCommand($"SELECT COUNT({lookup})", connection);
        return (int)(await command.ExecuteScalarAsync(CancellationToken))!;
    }
}
