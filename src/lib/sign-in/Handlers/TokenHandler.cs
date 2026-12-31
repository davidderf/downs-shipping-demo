using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OpenIddict.Server.AspNetCore;

namespace Downs.SignIn.Handlers;

/// <summary>Exchanges a code for tokens. OpenIddict has already checked the code.</summary>
/// <remarks>
/// Errors pass through to <see cref="Middleware.SignInTroubleMiddleware"/>, as in
/// <see cref="AuthorizeHandler"/>.
/// </remarks>
internal sealed class TokenHandler(ILogger<TokenHandler> logger)
{
    public async Task<IResult> HandleAsync(HttpContext context)
    {
        logger.LogDebug("Exchanging a code for tokens");
        var code = await context.AuthenticateAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
        return Results.SignIn(
            code.Principal
                ?? throw new InvalidOperationException("OpenIddict did not read the code."),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
    }
}
