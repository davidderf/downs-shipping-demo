using Downs.Modules.Users.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Downs.Database.Config;

/// <summary>Applies each module's new migrations to the shared database.</summary>
internal sealed class DatabaseMigrator(ILogger<DatabaseMigrator> logger)
{
    public async Task MigrateAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        // Fails here when the database is missing. EF Core would create one, on a paid tier.
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var usersContext = new UsersDbContext(UsersDbContext.CreateOptions(connection));
        await ApplyNewMigrationsAsync(usersContext, cancellationToken);
    }

    private async Task ApplyNewMigrationsAsync(
        DbContext context,
        CancellationToken cancellationToken
    )
    {
        var contextName = context.GetType().Name;
        var newMigrations = (
            await context.Database.GetPendingMigrationsAsync(cancellationToken)
        ).ToList();
        if (newMigrations.Count == 0)
        {
            logger.LogInformation("{DbContext} has no new migrations", contextName);
            return;
        }

        foreach (var migration in newMigrations)
        {
            logger.LogInformation(
                "Applying {DbContext} migration {Migration}",
                contextName,
                migration
            );
        }

        await context.Database.MigrateAsync(cancellationToken);
    }
}
