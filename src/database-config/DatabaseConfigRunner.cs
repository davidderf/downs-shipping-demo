using Downs.Shared.Logging;
using Microsoft.Extensions.Logging;

namespace Downs.Database.Config;

/// <summary>Runs the steps in order and stops at the first one that fails.</summary>
internal sealed class DatabaseConfigRunner(ILogger<DatabaseConfigRunner> logger)
{
    /// <returns>The program's exit code: 0, or 1 when a step failed.</returns>
    public async Task<int> RunAsync(
        IReadOnlyList<ConfigStep> steps,
        CancellationToken cancellationToken
    )
    {
        foreach (var step in steps)
        {
            logger.LogInformation("Starting step: {StepName}", step.Name);
            try
            {
                await step.ExecuteAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(
                    "Step failed: {StepName}. {ExceptionTypes}, SQL error {SqlErrorNumber}, "
                        + "at {SourceLine}",
                    step.Name,
                    LogSafeErrorDetails.ListTypes(exception),
                    DatabaseWaiter.FindSqlErrorNumber(exception)?.ToString() ?? "none",
                    LogSafeErrorDetails.FindSourceLine(exception)
                );
                return 1;
            }
        }

        logger.LogInformation("The database is ready for the apps");
        return 0;
    }
}
