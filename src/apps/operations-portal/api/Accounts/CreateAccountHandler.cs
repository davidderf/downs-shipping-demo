using Downs.Modules.Users.Handlers;
using Downs.Modules.Users.Models;
using Downs.Shared.Logging;

namespace Downs.OperationsPortal.Api.Accounts;

internal sealed class CreateAccountHandler(
    AccountsHandler accounts,
    ILogger<CreateAccountHandler> logger
)
{
    internal async Task<IResult> HandleAsync(NewAccount account)
    {
        try
        {
            // The answer shows the username as it is stored
            account = account with { Username = account.Username?.Trim() };
            var result = await accounts.CreateAsync(account);
            if (result.UserId is { } userId)
            {
                return Results.Created(
                    (string?)null,
                    new CreatedAccountResponse(
                        userId,
                        account.Username!,
                        account.FirstName!,
                        account.LastName!
                    )
                );
            }

            return result.IsUsernameTaken
                ? Results.Problem(
                    "The username is taken.",
                    statusCode: StatusCodes.Status409Conflict
                )
                : Results.ValidationProblem(result.Problems);
        }
        catch (Exception exception)
        {
            // Without the exception itself, because a database error can quote a stored value
            logger.LogError(
                "Failed to create an account: {ExceptionTypes} at {SourceLine}",
                LogSafeErrorDetails.ListTypes(exception),
                LogSafeErrorDetails.FindSourceLine(exception)
            );
            return Results.Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

internal sealed record CreatedAccountResponse(
    Guid Id,
    string Username,
    string FirstName,
    string LastName
)
{
    // A record's own version would print the names
    public override string ToString() => nameof(CreatedAccountResponse);
}
