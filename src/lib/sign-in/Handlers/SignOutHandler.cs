using System.Security.Claims;
using Downs.Modules.Users.Handlers;
using Downs.SignIn.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OpenIddict.Server.AspNetCore;

namespace Downs.SignIn.Handlers;

/// <summary>
/// Ends the session that the ID token names, then returns to the portal. OpenIddict has already
/// checked the ID token, and <see cref="Middleware.SignOutCookieMiddleware"/> has removed the cookie.
/// </summary>
/// <remarks>
/// Errors pass through to <see cref="Middleware.SignInTroubleMiddleware"/>, as in
/// <see cref="AuthorizeHandler"/>.
/// </remarks>
internal sealed class SignOutHandler(
    SessionsHandler sessions,
    SignInSettings settings,
    ILogger<SignOutHandler> logger
)
{
    public async Task<IResult> HandleAsync(HttpContext context)
    {
        logger.LogDebug("Signing out");
        var idToken = await context.AuthenticateAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
        if (
            Guid.TryParse(
                idToken.Principal?.FindFirstValue(SessionCookie.SessionIdClaim),
                out var sessionId
            )
        )
        {
            await sessions.EndAsync(sessionId, context.RequestAborted);
        }
        else
        {
            // Another website can open this address, so it can't end a session without the ID token
            logger.LogInformation("Signed out without an ID token, so no session was ended");
        }

        return Results.SignOut(
            // Used only when the request doesn't say where to return to
            new AuthenticationProperties { RedirectUri = settings.PortalOrigin.AbsoluteUri },
            [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]
        );
    }
}
