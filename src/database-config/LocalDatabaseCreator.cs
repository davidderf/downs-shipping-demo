using Downs.Modules.Users.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Downs.Database.Config;

/// <summary>
/// Creates the database when it is missing. Only for local use: on Azure, Terraform creates it, and
/// one made here would be on a paid tier.
/// </summary>
internal static class LocalDatabaseCreator
{
    public static async Task EnsureCreatedAsync(
        string connectionString,
        CancellationToken cancellationToken
    )
    {
        // EF Core connects a second time, to create the database. Without this setting, the driver
        // forgets the password after the first time
        var keepsPassword = new SqlConnectionStringBuilder(connectionString)
        {
            PersistSecurityInfo = true,
        };
        await using var context = new UsersDbContext(
            UsersDbContext.CreateOptions(
                new SqlConnection(keepsPassword.ConnectionString),
                contextOwnsConnection: true
            )
        );
        // Doesn't create tables, which is the migrations' work
        var creator = context.Database.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync(cancellationToken))
        {
            await creator.CreateAsync(cancellationToken);
        }
    }
}
