using Downs.SignIn.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;

namespace Downs.SignIn.Middleware;

/// <summary>
/// Removes the session cookie in an answer of its own, before anything can fail or wait. Ending the
/// session may take a minute while the database wakes, and someone who closes the tab before then
/// would otherwise still be signed in.
/// </summary>
internal sealed class SignOutCookieMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var sessionId = await SessionCookie.ReadSessionIdAsync(context);
        await SessionCookie.RemoveAsync(context);
        if (sessionId is not null)
        {
            // The browser comes straight back without the cookie, and then the session ends
            context.Response.Redirect(context.Request.GetEncodedPathAndQuery());
            return;
        }

        await next(context);
    }
}
