using System.Data.Common;
using Downs.Modules.Users.Database.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Downs.Modules.Users.Database;

public sealed class UsersDbContext(DbContextOptions<UsersDbContext> options)
    : IdentityUserContext<User, Guid>(options)
{
    public const string SchemaName = "users";

    public DbSet<Session> Sessions => Set<Session>();

    public static DbContextOptions<UsersDbContext> CreateOptions(
        DbConnection connection,
        bool contextOwnsConnection = false
    )
    {
        var options = new DbContextOptionsBuilder<UsersDbContext>();
        options.UseSqlServer(connection, contextOwnsConnection, sqlServer =>
            sqlServer
                .EnableRetryOnFailure()
                // Each module keeps its own history, so modules migrate independently
                .MigrationsHistoryTable("__EFMigrationsHistory", SchemaName)
        );
        options.UseOpenIddict<Guid>();
        return options.Options;
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(SchemaName);
        base.OnModelCreating(builder);

        builder.Entity<User>(user =>
        {
            user.Property(u => u.FirstName).HasMaxLength(User.MaxNameLength);
            user.Property(u => u.LastName).HasMaxLength(User.MaxNameLength);
        });
        builder.Entity<Session>(session =>
        {
            session.Property(s => s.SecurityStamp).HasMaxLength(256);
            session.HasOne<User>().WithMany().HasForeignKey(s => s.UserId);
        });
    }
}
