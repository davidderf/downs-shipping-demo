using Downs.Shared.Logging;
using Downs.SignIn.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.Logging;

namespace Downs.SignIn.Middleware;

/// <summary>
/// Answers when the OAuth addresses fail, most often because the database can't be reached.
/// OpenIddict uses the database outside our handlers, so they can't catch those errors.
/// </summary>
internal sealed class SignInTroubleMiddleware(
    RequestDelegate next,
    TimeProvider timeProvider,
    ILogger<SignInTroubleMiddleware> logger
)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var requestAborted = context.RequestAborted;
        using var limit = new SignInTimeLimit(timeProvider, requestAborted);
        context.RequestAborted = limit.Token;
        try
        {
            await next(context);
        }
        catch (Exception) when (requestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Sign-in request cancelled, the browser stopped waiting");
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            // Without the exception itself, because a database error can quote a stored value
            logger.LogError(
                "Could not answer the sign-in address {Route}: {ExceptionTypes} at {SourceLine}",
                FindRoute(context),
                LogSafeErrorDetails.ListTypes(exception),
                LogSafeErrorDetails.FindSourceLine(exception)
            );
            context.RequestAborted = requestAborted;
            await AnswerAsync(context);
        }
        finally
        {
            context.RequestAborted = requestAborted;
        }
    }

    private static async Task AnswerAsync(HttpContext context)
    {
        var address = context.Request.GetEncodedPathAndQuery();
        switch (FindRoute(context))
        {
            case SignInPaths.Authorize:
                context.Response.Redirect(SignInPaths.ToTrouble(address));
                break;
            case SignInPaths.SignOut:
                context.Response.Redirect(SignInPaths.ToSignOutTrouble(address));
                break;
            default:
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsJsonAsync(
                    new { error = "temporarily_unavailable" },
                    context.RequestAborted
                );
                break;
        }
    }

    private static string FindRoute(HttpContext context) =>
        context.Request.Path.StartsWithSegments(SignInPaths.Authorize) ? SignInPaths.Authorize
        : context.Request.Path.StartsWithSegments(SignInPaths.SignOut) ? SignInPaths.SignOut
        : "/connect";
}
