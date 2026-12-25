using System.Reflection;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Downs.OperationsPortal.Api.CommitVersion;

internal sealed class GetCommitVersionHandler(ILogger<GetCommitVersionHandler> logger)
{
    private const string UnknownCommit = "unknown";

    internal Results<Ok<CommitVersionResponse>, ProblemHttpResult> Handle()
    {
        try
        {
            logger.LogDebug("Getting commit version");
            var informationalVersion = typeof(GetCommitVersionHandler)
                .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion;
            var response = new CommitVersionResponse(
                FromInformationalVersion(informationalVersion)
            );
            logger.LogDebug(
                "Returning commit version from {InformationalVersion}",
                informationalVersion
            );
            return TypedResults.Ok(response);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to read the commit this API was built from");
            return TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // The build writes the commit after a "+", such as 1.0.0+abc123
    internal static string FromInformationalVersion(string? informationalVersion)
    {
        var commit = informationalVersion?.Split('+', 2).ElementAtOrDefault(1);
        return string.IsNullOrEmpty(commit) ? UnknownCommit : commit;
    }
}

internal sealed record CommitVersionResponse(string Commit);
