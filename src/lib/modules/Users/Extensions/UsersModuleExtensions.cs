using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Downs.Modules.Users.Handlers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Downs.Modules.Users.Extensions;

public static class UsersModuleExtensions
{
    public static IServiceCollection AddUsersModule(
        this IServiceCollection services,
        string connectionString
    )
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped(_ => new UsersDbContext(
            UsersDbContext.CreateOptions(
                new SqlConnection(connectionString),
                contextOwnsConnection: true
            )
        ));
        services
            .AddIdentityCore<User>(options =>
            {
                // Length is the only password rule, and AccountsHandler checks it
                options.Password.RequiredLength = AccountsHandler.MinPasswordLength;
                options.Password.RequiredUniqueChars = 1;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<UsersDbContext>();
        services
            .AddOpenIddict()
            .AddCore(core =>
                core.UseEntityFrameworkCore()
                    .UseDbContext<UsersDbContext>()
                    .ReplaceDefaultEntities<Guid>()
            );
        services.AddScoped<AccountsHandler>();
        services.AddScoped<DatabaseConnector>();
        services.AddScoped<PasswordCheckHandler>();
        services.AddScoped<SessionsHandler>();
        return services;
    }
}
