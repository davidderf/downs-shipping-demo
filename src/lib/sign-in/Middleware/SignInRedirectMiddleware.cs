using Downs.SignIn.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.Logging;

namespace Downs.SignIn.Middleware;

/// <summary>
/// Shows the sign-in page before OpenIddict sees the request, because OpenIddict starts by looking
/// up its client in the database, which may be paused. OpenIddict still checks the whole request
/// when the browser returns with a session.
/// </summary>
internal sealed class SignInRedirectMiddleware(
    RequestDelegate next,
    ILogger<SignInRedirectMiddleware> logger
)
{
    /// <summary>
    /// The page sends the ID of a session that ended. Its cookie may still be here, and must not
    /// sign the person back in. A cookie from a newer sign-in stays.
    /// </summary>
    private const string EndedSessionParameter = "ended_session";

    public async Task InvokeAsync(HttpContext context)
    {
        var sessionId = await SessionCookie.ReadSessionIdAsync(context);
        if (sessionId is not null && sessionId == ReadEndedSessionId(context))
        {
            logger.LogDebug("Removing the cookie of session {SessionId}, which ended", sessionId);
            await SessionCookie.RemoveAsync(context);
            sessionId = null;
        }

        if (sessionId is null)
        {
            logger.LogDebug("Showing the sign-in page, no session to continue");
            context.Response.Redirect(
                SignInPaths.ToSignIn(context.Request.GetEncodedPathAndQuery())
            );
            return;
        }

        await next(context);
    }

    private static Guid? ReadEndedSessionId(HttpContext context) =>
        Guid.TryParse(context.Request.Query[EndedSessionParameter], out var sessionId)
            ? sessionId
            : null;
}
