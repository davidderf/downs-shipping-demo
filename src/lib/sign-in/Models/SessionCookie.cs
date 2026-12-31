using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace Downs.SignIn.Models;

/// <summary>
/// The cookie that says which session this browser has, and nothing else. It can't be used to call
/// the API.
/// </summary>
internal static class SessionCookie
{
    public const string Scheme = "SignInSession";
    public const string SessionIdClaim = "sid";

    /// <summary>
    /// Null without a readable cookie. Doesn't check whether the session may continue.
    /// </summary>
    public static async Task<Guid?> ReadSessionIdAsync(HttpContext context)
    {
        var cookie = await context.AuthenticateAsync(Scheme);
        return Guid.TryParse(cookie.Principal?.FindFirstValue(SessionIdClaim), out var sessionId)
            ? sessionId
            : null;
    }

    public static Task WriteAsync(HttpContext context, Guid sessionId) =>
        context.SignInAsync(
            Scheme,
            new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(SessionIdClaim, sessionId.ToString())], Scheme)
            )
        );

    public static Task RemoveAsync(HttpContext context) => context.SignOutAsync(Scheme);
}
