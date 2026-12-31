using System.Security.Claims;
using Downs.Modules.Users.Handlers;
using Downs.Modules.Users.Models;
using Downs.SignIn.Models;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Downs.SignIn.Handlers;

/// <summary>
/// Gives the portal's page a code, if this browser has a session that may continue. OpenIddict has
/// already checked the request.
/// </summary>
/// <remarks>
/// Errors pass through to <see cref="Middleware.SignInTroubleMiddleware"/>, because OpenIddict uses
/// the database before and after this handler, and all of those errors need the same answer.
/// </remarks>
internal sealed class AuthorizeHandler(
    SessionsHandler sessions,
    SignInSettings settings,
    ILogger<AuthorizeHandler> logger
)
{
    public async Task<IResult> HandleAsync(HttpContext context)
    {
        logger.LogDebug("Checking whether a browser is signed in");
        var sessionId = await SessionCookie.ReadSessionIdAsync(context);
        var session = sessionId is null
            ? null
            : await sessions.RenewAsync(sessionId.Value, context.RequestAborted);
        if (session is null)
        {
            logger.LogInformation("Asking for a new sign-in");
            await SessionCookie.RemoveAsync(context);
            return Results.Redirect(SignInPaths.ToSignIn(context.Request.GetEncodedPathAndQuery()));
        }

        var request = context.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("OpenIddict did not handle this request.");
        var identity = CreateIdentity(session);
        identity.SetScopes(request.GetScopes());
        identity.SetResources(settings.ApiAudience);
        logger.LogDebug("Giving the page a code for session {SessionId}", session.SessionId);
        return Results.SignIn(
            new ClaimsPrincipal(identity),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
    }

    private static ClaimsIdentity CreateIdentity(ActiveSession session)
    {
        var identity = new ClaimsIdentity(nameof(SignIn), Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, session.UserId.ToString());
        identity.SetClaim(SessionCookie.SessionIdClaim, session.SessionId.ToString());
        identity.SetClaim(Claims.AuthenticationTime, session.PasswordEnteredAt.ToUnixTimeSeconds());
        identity.SetClaim(Claims.GivenName, session.FirstName);
        identity.SetClaim(Claims.FamilyName, session.LastName);
        // The ID token goes into the sign-out address, so it must never hold a name
        identity.SetDestinations(claim =>
            claim.Type is Claims.GivenName or Claims.FamilyName
                ? [Destinations.AccessToken]
                : [Destinations.AccessToken, Destinations.IdentityToken]
        );
        return identity;
    }
}
