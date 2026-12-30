using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Xunit;

namespace Downs.Testing;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder(
        "mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04"
    ).Build();

    public async ValueTask InitializeAsync() =>
        await _container.StartAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    // As on Azure, the database exists and is empty before the first migration
    public async Task<SqlConnection> ConnectToNewDatabaseAsync()
    {
        var databaseName = $"Test{Guid.NewGuid():N}";
        await using var server = new SqlConnection(_container.GetConnectionString());
        await server.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = server.CreateCommand();
        // A database name can't be a SQL parameter. This one is generated above.
        command.CommandText = $"CREATE DATABASE [{databaseName}]";
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        return ConnectTo(databaseName);
    }

    public SqlConnection ConnectTo(string databaseName) =>
        new(
            new SqlConnectionStringBuilder(_container.GetConnectionString())
            {
                InitialCatalog = databaseName,
                // Otherwise the driver waits 10 seconds and tries again when a connection fails
                ConnectRetryCount = 0,
            }.ConnectionString
        );
}
