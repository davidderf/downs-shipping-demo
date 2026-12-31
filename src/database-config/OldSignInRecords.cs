using Downs.Modules.Users.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;

namespace Downs.Database.Config;

/// <summary>
/// Deletes sign-in records that nobody can use any more. It runs on each deployment, because a
/// timer in the API would keep the database awake.
/// </summary>
internal sealed class OldSignInRecords(
    UsersDbContext context,
    IOpenIddictTokenManager tokens,
    IOpenIddictAuthorizationManager authorizations,
    TimeProvider timeProvider,
    ILogger<OldSignInRecords> logger
)
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(14);

    public async Task DeleteAsync(CancellationToken cancellationToken)
    {
        var oldest = timeProvider.GetUtcNow() - KeepFor;
        // Tokens first, because an authorization stays while it still has tokens
        var tokenCount = await tokens.PruneAsync(oldest, cancellationToken);
        var authorizationCount = await authorizations.PruneAsync(oldest, cancellationToken);
        // A session that nobody ended stops by itself soon after its last renewal
        var sessionCount = await context
            .Sessions.Where(session => (session.EndedAt ?? session.LastRenewedAt) < oldest)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogInformation(
            "Deleted {TokenCount} tokens, {AuthorizationCount} authorizations and "
                + "{SessionCount} sessions that ended over {Days} days ago",
            tokenCount,
            authorizationCount,
            sessionCount,
            KeepFor.TotalDays
        );
    }
}
