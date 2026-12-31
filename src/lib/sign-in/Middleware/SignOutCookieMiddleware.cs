using Downs.SignIn.Models;
using Microsoft.AspNetCore.Http;

namespace Downs.SignIn.Middleware;

/// <summary>
/// Removes the session cookie before anything can fail. Otherwise this browser would still be signed
/// in after a sign-out that OpenIddict refused, or that couldn't reach the database.
/// </summary>
internal sealed class SignOutCookieMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await SessionCookie.RemoveAsync(context);
        await next(context);
    }
}
