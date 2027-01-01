using System.Security.Claims;
using Downs.Modules.Users.Handlers;
using Downs.SignIn.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Downs.SignIn.Handlers;

/// <summary>
/// Exchanges a code or a refresh token for new tokens, if its session may continue. OpenIddict has
/// already checked the code or refresh token itself.
/// </summary>
/// <remarks>
/// Errors pass through to <see cref="Middleware.SignInTroubleMiddleware"/>, as in
/// <see cref="AuthorizeHandler"/>.
/// </remarks>
internal sealed class TokenHandler(
    SessionsHandler sessions,
    SignInSettings settings,
    ILogger<TokenHandler> logger
)
{
    public async Task<IResult> HandleAsync(HttpContext context)
    {
        logger.LogDebug("Exchanging a code or refresh token for new tokens");
        var received = await context.AuthenticateAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
        var principal = received.Principal
            ?? throw new InvalidOperationException("OpenIddict did not read the token.");
        var sessionId = Guid.Parse(principal.FindFirstValue(SessionCookie.SessionIdClaim)!);
        var session = await sessions.RenewAsync(sessionId, context.RequestAborted);
        if (session is null)
        {
            logger.LogInformation("Refused new tokens for session {SessionId}", sessionId);
            return Results.Forbid(
                new AuthenticationProperties(
                    new Dictionary<string, string?>
                    {
                        [OpenIddictServerAspNetCoreConstants.Properties.Error] =
                            Errors.InvalidGrant,
                    }
                ),
                [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]
            );
        }

        logger.LogDebug("Giving the page new tokens for session {SessionId}", sessionId);
        return Results.SignIn(
            SessionIdentity.Create(session, settings.ApiAudience, principal.GetScopes()),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
    }
}
