namespace Downs.OperationsPortal.Api.CommitVersion;

internal static class CommitVersionEndpoints
{
    internal static void MapCommitVersionEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapGet("/api/commit-version", (GetCommitVersionHandler handler) => handler.Handle())
            .AllowAnonymous();
}
