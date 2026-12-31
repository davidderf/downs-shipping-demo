using System.Diagnostics;
using Downs.Testing;
using Microsoft.Data.SqlClient;
using Xunit;

namespace Downs.Database.Config.Tests.Integration;

/// <summary>Runs the whole program as docker compose does.</summary>
public sealed class LocalProgramTests(SqlServerFixture sqlServer) : IClassFixture<SqlServerFixture>
{
    [Fact]
    public async Task Run_MissingDatabase_CreatesItWithTablesAndClient_AndCanRunAgain()
    {
        await using var connection = sqlServer.ConnectTo("LocalProgram");
        var connectionString = connection.ConnectionString;

        foreach (var _ in Enumerable.Range(1, 2))
        {
            var (exitCode, output) = await RunProgramAsync(connectionString);

            Assert.True(exitCode == 0, output);
            Assert.Contains("The database is ready for the apps", output);
            Assert.DoesNotContain("Give the API its access", output);
            Assert.DoesNotContain(
                new SqlConnectionStringBuilder(connectionString).Password,
                output
            );
        }

        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "SELECT COUNT(*) FROM users.OpenIddictApplications WHERE ClientId = 'operations-portal'",
            connection
        );
        Assert.Equal(1, await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    private static async Task<(int ExitCode, string Output)> RunProgramAsync(
        string connectionString
    )
    {
        var start = new ProcessStartInfo("dotnet", [typeof(ConfigStep).Assembly.Location])
        {
            RedirectStandardOutput = true,
        };
        start.Environment["PORTAL_ORIGIN"] = "http://localhost:5173";
        start.Environment["LOCAL_CONNECTION_STRING"] = connectionString;
        using var program = Process.Start(start)!;
        var output = await program.StandardOutput.ReadToEndAsync(
            TestContext.Current.CancellationToken
        );
        await program.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (program.ExitCode, output);
    }
}
