using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Downs.Modules.Users.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Downs.Modules.Users.Handlers;

/// <summary>Starts, renews and ends sessions. A session is one sign-in in one browser.</summary>
public sealed class SessionsHandler(
    UsersDbContext context,
    TimeProvider timeProvider,
    ILogger<SessionsHandler> logger
)
{
    private static readonly TimeSpan MaxTimeSinceRenewal = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MaxTimeSincePassword = TimeSpan.FromHours(8);

    public async Task<Guid> StartAsync(CheckedUser user, CancellationToken cancellationToken)
    {
        logger.LogDebug("Starting a session for account {UserId}", user.UserId);
        var now = timeProvider.GetUtcNow();
        var session = new Session
        {
            UserId = user.UserId,
            PasswordEnteredAt = now,
            LastRenewedAt = now,
            SecurityStamp = user.SecurityStamp,
        };
        context.Sessions.Add(session);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Started session {SessionId} for account {UserId}",
            session.Id,
            user.UserId
        );
        return session.Id;
    }

    /// <summary>Records that the session is in use, if it may still continue.</summary>
    /// <returns>
    /// Null when it is unknown, has ended or reached a time limit, or when its user has a new
    /// password.
    /// </returns>
    public async Task<ActiveSession?> RenewAsync(
        Guid sessionId,
        CancellationToken cancellationToken
    )
    {
        logger.LogDebug("Renewing session {SessionId}", sessionId);
        var now = timeProvider.GetUtcNow();
        var oldestRenewal = now - MaxTimeSinceRenewal;
        var oldestPassword = now - MaxTimeSincePassword;
        // One statement checks and renews, so the session can't end or change in between
        var renewedCount = await context
            .Sessions.Where(session =>
                session.Id == sessionId
                && session.EndedAt == null
                && session.LastRenewedAt > oldestRenewal
                && session.PasswordEnteredAt > oldestPassword
                && context.Users.Any(user =>
                    user.Id == session.UserId && user.SecurityStamp == session.SecurityStamp
                )
            )
            .ExecuteUpdateAsync(
                sessions => sessions.SetProperty(session => session.LastRenewedAt, now),
                cancellationToken
            );
        if (renewedCount == 0)
        {
            logger.LogInformation("Session {SessionId} can't continue", sessionId);
            return null;
        }

        var activeSession = await context
            .Sessions.Where(session => session.Id == sessionId)
            .Join(
                context.Users,
                session => session.UserId,
                user => user.Id,
                (session, user) =>
                    new ActiveSession(
                        session.Id,
                        user.Id,
                        user.FirstName,
                        user.LastName,
                        session.PasswordEnteredAt
                    )
            )
            .SingleAsync(cancellationToken);
        logger.LogDebug("Renewed session {SessionId}", sessionId);
        return activeSession;
    }

    /// <summary>Ends the session. Does nothing when it is unknown or has already ended.</summary>
    public async Task EndAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        logger.LogDebug("Ending session {SessionId}", sessionId);
        var now = timeProvider.GetUtcNow();
        var endedCount = await context
            .Sessions.Where(session => session.Id == sessionId && session.EndedAt == null)
            .ExecuteUpdateAsync(
                sessions => sessions.SetProperty(session => session.EndedAt, now),
                cancellationToken
            );
        logger.LogInformation(
            endedCount == 0
                ? "Session {SessionId} is unknown or had already ended"
                : "Ended session {SessionId}",
            sessionId
        );
    }
}
