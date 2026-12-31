using Downs.SignIn.Endpoints;
using Downs.SignIn.Handlers;
using Downs.SignIn.Middleware;
using Downs.SignIn.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Server.OpenIddictServerEvents;
using RsaSecurityKey = Microsoft.IdentityModel.Tokens.RsaSecurityKey;

namespace Downs.SignIn.Extensions;

public static class SignInExtensions
{
    /// <summary>
    /// Adds the sign-in page and the OAuth addresses, and closes every endpoint that has no rule of
    /// its own to anyone without an access token for this portal. Needs the Users module.
    /// </summary>
    public static IServiceCollection AddSignIn(
        this IServiceCollection services,
        SignInSettings settings
    )
    {
        services.AddSingleton(settings);
        services.AddScoped<SignInHandler>();
        services.AddScoped<AuthorizeHandler>();
        services.AddScoped<TokenHandler>();
        services.AddScoped<SignOutHandler>();
        services.AddSingleton<UserInfoHandler>();
        services.AddRazorPages().AddApplicationPart(typeof(SignInExtensions).Assembly);
        services.AddOpenIddictServer(settings);
        services.AddCookies();
        services.AddClosedByDefault();
        services.AddLogging(HidePrivateValues);
        return services;
    }

    /// <summary>
    /// Goes before the app's own endpoints. Files that the sign-in page needs must be served before
    /// this, because it closes everything else.
    /// </summary>
    public static WebApplication UseSignIn(this WebApplication app)
    {
        app.UseWhen(
            context =>
                context.Request.Path.StartsWithSegments("/connect")
                || context.Request.Path.StartsWithSegments(SignInPaths.SignIn),
            signIn => signIn.UseMiddleware<SignInHeadersMiddleware>()
        );
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/connect"),
            oauth => oauth.UseMiddleware<SignInTroubleMiddleware>()
        );
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments(SignInPaths.Authorize),
            authorize => authorize.UseMiddleware<SignInRedirectMiddleware>()
        );
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments(SignInPaths.SignOut),
            signOut => signOut.UseMiddleware<SignOutCookieMiddleware>()
        );
        app.UseWhen(
            context =>
                context.Request.Path.StartsWithSegments(SignInPaths.Authorize)
                || context.Request.Path.StartsWithSegments(SignInPaths.Token)
                || context.Request.Path.StartsWithSegments(SignInPaths.SignOut),
            oauth => oauth.UseMiddleware<SignInDatabaseMiddleware>()
        );
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapSignInEndpoints();
        return app;
    }

    private static void AddOpenIddictServer(
        this IServiceCollection services,
        SignInSettings settings
    )
    {
        services
            .AddOpenIddict()
            .AddServer(server =>
            {
                server
                    .SetAuthorizationEndpointUris(SignInPaths.Authorize)
                    .SetTokenEndpointUris(SignInPaths.Token)
                    .SetEndSessionEndpointUris(SignInPaths.SignOut)
                    .AllowAuthorizationCodeFlow()
                    .AllowRefreshTokenFlow()
                    .RequireProofKeyForCodeExchange()
                    .SetAccessTokenLifetime(TimeSpan.FromMinutes(5))
                    .SetRefreshTokenLifetime(TimeSpan.FromMinutes(30))
                    .AddSigningKey(new RsaSecurityKey(settings.SigningKey))
                    .AddEncryptionKey(new RsaSecurityKey(settings.EncryptionKey));
                server
                    .UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough()
                    .EnableEndSessionEndpointPassthrough();
                // First, because OpenIddict's own handlers would write an error page
                server.AddEventHandler<ApplyEndSessionResponseContext>(handler =>
                    handler.UseSingletonHandler<RefusedSignOutHandler>().SetOrder(int.MinValue)
                );
            })
            .AddValidation(validation =>
            {
                validation.AddAudiences(settings.ApiAudience);
                validation.UseLocalServer();
                validation.UseAspNetCore();
            });
        services
            .AddOptions<OpenIddictServerAspNetCoreOptions>()
            .Configure<IHostEnvironment>(
                (options, environment) =>
                    options.DisableTransportSecurityRequirement = environment.IsDevelopment()
            );
    }

    private static void AddCookies(this IServiceCollection services)
    {
        services
            .AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
            .AddCookie(SessionCookie.Scheme);
        services
            .AddOptions<CookieAuthenticationOptions>(SessionCookie.Scheme)
            .Configure<IHostEnvironment>(
                (options, environment) =>
                {
                    ProtectCookie(options.Cookie, "sign-in-session", environment);
                    // The longest that a session can last. The database has the exact limits
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = false;
                }
            );
        services
            .AddOptions<AntiforgeryOptions>()
            .Configure<IHostEnvironment>(
                (options, environment) => ProtectCookie(options.Cookie, "sign-in-form", environment)
            );
    }

    // Lax and not Strict, because the browser comes from the portal, which is another website
    private static void ProtectCookie(
        CookieBuilder cookie,
        string name,
        IHostEnvironment environment
    )
    {
        cookie.Name = name;
        cookie.HttpOnly = true;
        cookie.SameSite = SameSiteMode.Lax;
        cookie.SecurePolicy = environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
    }

    private static void AddClosedByDefault(this IServiceCollection services)
    {
        var needsAccessToken = new AuthorizationPolicyBuilder(
            OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
        )
            .RequireAuthenticatedUser()
            .Build();
        services
            .AddAuthorizationBuilder()
            .SetDefaultPolicy(needsAccessToken)
            .SetFallbackPolicy(needsAccessToken);
    }

    // In code, so that no environment's settings can turn these logs on. They can hold tokens,
    // addresses with codes, and what someone entered
    private static void HidePrivateValues(ILoggingBuilder logging)
    {
        logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        logging.AddFilter("OpenIddict", LogLevel.Warning);
        // Warns on every sign-in page that it replaced our cache header, although both say no-store
        logging.AddFilter("Microsoft.AspNetCore.Antiforgery", LogLevel.Error);
        // These log exceptions that our own code also logs, without their messages
        logging.AddFilter("OpenIddict.Server.OpenIddictServerDispatcher", LogLevel.None);
        logging.AddFilter("OpenIddict.Validation.OpenIddictValidationDispatcher", LogLevel.None);
    }
}
