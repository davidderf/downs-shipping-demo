using System.Security.Claims;
using Downs.SignIn.Handlers;
using Downs.SignIn.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Downs.SignIn.Endpoints;

internal static class SignInEndpoints
{
    internal static void MapSignInEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapRazorPages().AllowAnonymous();
        endpoints
            .MapGet(SignInPaths.Authorize, (HttpContext context, AuthorizeHandler handler) =>
                handler.HandleAsync(context)
            )
            .AllowAnonymous();
        endpoints
            .MapPost(SignInPaths.Token, (HttpContext context, TokenHandler handler) =>
                handler.HandleAsync(context)
            )
            .AllowAnonymous();
        endpoints
            .MapGet(SignInPaths.SignOut, (HttpContext context, SignOutHandler handler) =>
                handler.HandleAsync(context)
            )
            .AllowAnonymous();
        // Needs an access token, like every endpoint without a rule of its own
        endpoints.MapGet(SignInPaths.UserInfo, (ClaimsPrincipal user, UserInfoHandler handler) =>
            handler.Handle(user)
        );
    }
}
