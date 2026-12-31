using System.Threading.RateLimiting;
using Downs.Modules.Users.Models;
using Microsoft.AspNetCore.Authentication;

namespace Downs.OperationsPortal.Api.Accounts;

/// <summary>Lets the owner create accounts and set passwords, with a key instead of a sign-in.</summary>
internal static class AccountsEndpoints
{
    private const string ManageAccountsPolicy = "ManageAccounts";
    private const string RateLimitPolicy = "Accounts";

    internal static void AddAccounts(this IServiceCollection services)
    {
        services.AddScoped<CreateAccountHandler>();
        services.AddScoped<SetPasswordHandler>();
        services
            .AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, AccountsKeyAuthentication>(
                AccountsKeyAuthentication.SchemeName,
                configureOptions: null
            );
        services
            .AddAuthorizationBuilder()
            .AddPolicy(ManageAccountsPolicy, policy =>
                policy
                    .AddAuthenticationSchemes(AccountsKeyAuthentication.SchemeName)
                    .RequireAuthenticatedUser()
            );
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(RateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                    }
                )
            );
        });
    }

    internal static void MapAccountsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var accounts = endpoints
            .MapGroup("/api/accounts")
            .RequireAuthorization(ManageAccountsPolicy)
            .RequireRateLimiting(RateLimitPolicy);
        accounts.MapPost("", (NewAccount account, CreateAccountHandler handler) =>
            handler.HandleAsync(account)
        );
        accounts.MapPut("/password", (SetPasswordRequest request, SetPasswordHandler handler) =>
            handler.HandleAsync(request)
        );
    }
}
