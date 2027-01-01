using Downs.SignIn.Models;
using Microsoft.AspNetCore.Http;

namespace Downs.SignIn.Middleware;

/// <summary>Limits what browsers and other websites can do with our sign-in addresses.</summary>
internal sealed class SignInHeadersMiddleware(RequestDelegate next, SignInSettings settings)
{
    // Chrome also applies form-action to the redirects after the form, which end at the portal
    private readonly string _contentSecurityPolicy =
        "default-src 'none'; style-src 'self'; font-src 'self'; img-src 'self'; "
        + $"form-action 'self' {settings.PortalOrigin.GetLeftPart(UriPartial.Authority)}; "
        + "frame-ancestors 'none'; base-uri 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = _contentSecurityPolicy;
        headers.CacheControl = "no-store";
        headers["Referrer-Policy"] = "no-referrer";
        headers.XContentTypeOptions = "nosniff";
        return next(context);
    }
}
