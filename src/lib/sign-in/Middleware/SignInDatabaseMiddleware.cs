using Downs.Modules.Users.Handlers;
using Microsoft.AspNetCore.Http;

namespace Downs.SignIn.Middleware;

/// <summary>
/// Connects to the database before OpenIddict does. OpenIddict's own database calls can't be
/// cancelled, so they would wait for a paused database for longer than our time limit.
/// </summary>
internal sealed class SignInDatabaseMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, DatabaseConnector database)
    {
        await database.ConnectAsync(context.RequestAborted);
        await next(context);
    }
}
