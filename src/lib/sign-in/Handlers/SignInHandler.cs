using Downs.Modules.Users.Handlers;
using Downs.Modules.Users.Models;
using Downs.Shared.Logging;
using Downs.SignIn.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Downs.SignIn.Handlers;

/// <summary>Checks what someone entered on the sign-in page, and starts their session.</summary>
internal sealed class SignInHandler(
    SessionsHandler sessions,
    PasswordCheckQueue queue,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<SignInHandler> logger
)
{
    /// <summary>
    /// Longer than a full queue of checks normally takes. An unknown username and a locked account
    /// need fewer database calls, so without this the time would tell them apart from a wrong
    /// password.
    /// </summary>
    private static readonly TimeSpan MinRefusalTime = TimeSpan.FromSeconds(2);

    public async Task<SignInResult> HandleAsync(
        string? username,
        string? password,
        CancellationToken requestAborted
    )
    {
        logger.LogDebug("Signing someone in");
        var startedAt = timeProvider.GetTimestamp();
        var place = queue.TryJoin(username);
        if (place is null)
        {
            logger.LogInformation("Sign-in stopped, too many at once for one username");
            return new(SignInOutcome.Trouble);
        }

        using var limit = new SignInTimeLimit(timeProvider, requestAborted);
        try
        {
            var user = await CheckPasswordAsync(place, username, password).WaitAsync(limit.Token);
            if (user is not null)
            {
                var sessionId = await sessions.StartAsync(user, limit.Token);
                logger.LogDebug("Signed someone in with session {SessionId}", sessionId);
                return new(SignInOutcome.SignedIn, sessionId);
            }

            logger.LogInformation("Sign-in refused");
            var remaining = MinRefusalTime - timeProvider.GetElapsedTime(startedAt);
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, timeProvider, requestAborted);
            }

            return new(SignInOutcome.Refused);
        }
        catch (Exception) when (requestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Sign-in cancelled, the browser stopped waiting");
            return new(SignInOutcome.Trouble);
        }
        catch (Exception exception)
        {
            // Without the exception itself, because a database error can quote a stored value
            logger.LogError(
                "Could not check a password or start a session: {ExceptionTypes} at {SourceLine}",
                LogSafeErrorDetails.ListTypes(exception),
                LogSafeErrorDetails.FindSourceLine(exception)
            );
            return new(SignInOutcome.Trouble);
        }
    }

    // The check can't be cancelled, and may still run after this request has given up waiting. With
    // its own scope, its database connection stays open until it ends, and so does its turn
    private async Task<CheckedUser?> CheckPasswordAsync(
        PasswordCheckQueue.Place place,
        string? username,
        string? password
    )
    {
        using var placeUntilChecked = place;
        await place.WaitForTurnAsync();
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<PasswordCheckHandler>()
            .CheckAsync(username, password);
    }
}
