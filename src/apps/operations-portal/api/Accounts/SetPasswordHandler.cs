using Downs.Modules.Users.Handlers;
using Downs.Shared.Logging;

namespace Downs.OperationsPortal.Api.Accounts;

internal sealed class SetPasswordHandler(
    AccountsHandler accounts,
    ILogger<SetPasswordHandler> logger
)
{
    // One answer for both reasons, so that a leaked key can't be used to find usernames
    private const string NotChanged =
        "The password was not changed. Check the username, "
        + "and that the password has 12 to 128 characters.";

    internal async Task<IResult> HandleAsync(SetPasswordRequest request)
    {
        try
        {
            return await accounts.SetPasswordAsync(request.Username, request.Password)
                ? Results.NoContent()
                : Results.Problem(NotChanged, statusCode: StatusCodes.Status404NotFound);
        }
        catch (Exception exception)
        {
            // Without the exception itself, because a database error can quote a stored value
            logger.LogError(
                "Failed to set an account's password: {ExceptionTypes} at {SourceLine}",
                LogSafeErrorDetails.ListTypes(exception),
                LogSafeErrorDetails.FindSourceLine(exception)
            );
            return Results.Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

internal sealed record SetPasswordRequest(string? Username, string? Password)
{
    // A record's own version would print the password
    public override string ToString() => nameof(SetPasswordRequest);
}
