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
    private const string PromptParameter = "prompt";
    private const string LoginPrompt = "login";

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Query[PromptParameter].ToString().Split(' ').Contains(LoginPrompt))
        {
            logger.LogDebug("Showing the sign-in page, a new sign-in was asked for");
            await SessionCookie.RemoveAsync(context);
            context.Response.Redirect(SignInPaths.ToSignIn(CreateAddressWithoutPrompt(context)));
            return;
        }

        if (await SessionCookie.ReadSessionIdAsync(context) is null)
        {
            logger.LogDebug("Showing the sign-in page, no session cookie");
            context.Response.Redirect(
                SignInPaths.ToSignIn(context.Request.GetEncodedPathAndQuery())
            );
            return;
        }

        await next(context);
    }

    // With the prompt still there, signing in would lead straight back to the sign-in page
    private static string CreateAddressWithoutPrompt(HttpContext context) =>
        SignInPaths.Authorize
        + QueryString.Create(
            context.Request.Query.Where(parameter => parameter.Key != PromptParameter)
        );
}
