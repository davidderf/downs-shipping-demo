using System.Data.Common;
using Downs.Modules.Users.Database.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Downs.Modules.Users.Database;

public sealed class UsersDbContext(DbContextOptions<UsersDbContext> options)
    : IdentityUserContext<User, Guid>(options)
{
    public const string SchemaName = "users";

    public static DbContextOptions<UsersDbContext> CreateOptions(DbConnection connection) =>
        new DbContextOptionsBuilder<UsersDbContext>()
            .UseSqlServer(connection, sqlServer =>
                sqlServer
                    .EnableRetryOnFailure()
                    // Each module keeps its own history, so modules migrate independently
                    .MigrationsHistoryTable("__EFMigrationsHistory", SchemaName)
            )
            .Options;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(SchemaName);
        base.OnModelCreating(builder);
    }
}
