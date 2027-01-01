using Downs.Shared.Logging;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Downs.Database.Config;

/// <summary>
/// Keeps connecting until the database answers. Azure pauses an idle database, and can take
/// 5 minutes to apply a new firewall rule.
/// </summary>
internal sealed class DatabaseWaiter(
    TimeProvider timeProvider,
    ILogger<DatabaseWaiter> logger,
    Func<Exception, int?> findSqlErrorNumber
)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromMinutes(10);

    public DatabaseWaiter(TimeProvider timeProvider, ILogger<DatabaseWaiter> logger)
        : this(timeProvider, logger, FindSqlErrorNumber) { }

    public async Task WaitAsync(
        Func<CancellationToken, Task> connect,
        CancellationToken cancellationToken
    )
    {
        var start = timeProvider.GetTimestamp();
        while (true)
        {
            try
            {
                await connect(cancellationToken);
                return;
            }
            catch (Exception exception)
                when (findSqlErrorNumber(exception) is { } sqlErrorNumber
                    && CanWaitingFix(sqlErrorNumber)
                    && timeProvider.GetElapsedTime(start) < WaitLimit
                )
            {
                logger.LogWarning(
                    "The database isn't ready, trying again in {RetryDelaySeconds} seconds: "
                        + "{ExceptionTypes}, SQL error {SqlErrorNumber}, at {SourceLine}",
                    RetryDelay.TotalSeconds,
                    LogSafeErrorDetails.ListTypes(exception),
                    sqlErrorNumber,
                    LogSafeErrorDetails.FindSourceLine(exception)
                );
            }

            await Task.Delay(RetryDelay, timeProvider, cancellationToken);
        }
    }

    public static bool CanWaitingFix(int sqlErrorNumber) =>
        sqlErrorNumber
            is 40613 // the database is paused or not available yet
                or 40615 // the firewall rule isn't applied yet
                or 40197 // Azure is moving or updating the database
                or 40501 // the service is busy
                or 49918 // the service has no room for the request right now
                or 49919 // too many create or update operations
                or 49920 // too many operations
                or 10053 // the connection was dropped
                or 10054 // the connection was reset
                or 10060 // the server didn't answer
                or 11001 // the server's name isn't known yet
                or 258 // the server didn't answer, as reported on Linux
                or 1225 // the connection was refused, as reported on Windows
                or 0 // the connection was refused or dropped, as reported on Linux
                or -2; // the connection timed out

    public static int? FindSqlErrorNumber(Exception exception) =>
        LogSafeErrorDetails
            .WithInnerExceptions(exception)
            .OfType<SqlException>()
            .FirstOrDefault()
            ?.Number;
}
