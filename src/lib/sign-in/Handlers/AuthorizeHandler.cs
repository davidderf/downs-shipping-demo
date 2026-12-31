using Downs.Modules.Users.Handlers;
using Downs.SignIn.Models;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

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
        logger.LogDebug("Giving the page a code for session {SessionId}", session.SessionId);
        return Results.SignIn(
            SessionIdentity.Create(session, settings.ApiAudience, request.GetScopes()),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
    }
}
