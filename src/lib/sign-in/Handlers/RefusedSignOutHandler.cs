using Downs.SignIn.Models;
using Microsoft.AspNetCore;
using Microsoft.Extensions.Logging;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Downs.SignIn.Handlers;

/// <summary>
/// Returns to the portal when OpenIddict refuses a sign-out, such as for an ID token made with a
/// replaced key. The cookie is already removed, so an error page would tell the person nothing useful.
/// </summary>
internal sealed class RefusedSignOutHandler(
    SignInSettings settings,
    ILogger<RefusedSignOutHandler> logger
) : IOpenIddictServerHandler<ApplyEndSessionResponseContext>
{
    public ValueTask HandleAsync(ApplyEndSessionResponseContext context)
    {
        if (context.Error is not null)
        {
            logger.LogInformation(
                "Sign-out request refused as {ErrorCode}, so no session was ended",
                context.Error
            );
            var request = context.Transaction.GetHttpRequest()
                ?? throw new InvalidOperationException("OpenIddict has no web request.");
            request.HttpContext.Response.Redirect(settings.PortalOrigin.AbsoluteUri);
            context.HandleRequest();
        }

        return ValueTask.CompletedTask;
    }
}
