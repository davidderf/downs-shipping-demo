using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Design;

namespace Downs.Modules.Users.Database;

// Used only by `dotnet ef`, which needs the model and never connects to add a migration
internal sealed class UsersDbContextFactory : IDesignTimeDbContextFactory<UsersDbContext>
{
    public UsersDbContext CreateDbContext(string[] args) =>
        new(
            UsersDbContext.CreateOptions(
                new SqlConnection("Server=design-time-only.invalid;Database=design-time-only")
            )
        );
}
