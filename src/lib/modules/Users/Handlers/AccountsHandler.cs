using System.Text.RegularExpressions;
using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Downs.Modules.Users.Models;
using Downs.Shared.Logging;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Downs.Modules.Users.Handlers;

/// <summary>Creates accounts and sets their passwords.</summary>
public sealed partial class AccountsHandler(
    UserManager<User> userManager,
    UsersDbContext context,
    ILogger<AccountsHandler> logger
)
{
    internal const int MinPasswordLength = 12;
    private const int MaxPasswordLength = 128;
    private const int MaxSaveAttempts = 10;

    public async Task<CreateAccountResult> CreateAsync(NewAccount account)
    {
        logger.LogDebug("Creating an account");
        // Signing in ignores spaces around the username too
        account = account with { Username = account.Username?.Trim() };
        var problems = FindProblems(account);
        if (problems.Count > 0)
        {
            logger.LogInformation(
                "Account not created, invalid fields: {FieldNames}",
                string.Join(", ", problems.Keys)
            );
            return new(null, IsUsernameTaken: false, problems);
        }

        var user = new User
        {
            UserName = account.Username,
            FirstName = account.FirstName!,
            LastName = account.LastName!,
        };
        IdentityResult result;
        try
        {
            result = await userManager.CreateAsync(user, account.Password!);
        }
        catch (DbUpdateException exception) when (IsDuplicate(exception))
        {
            // Another request took the username after Identity checked that it was free
            logger.LogWarning(
                "Could not create an account, duplicate {FieldName}: {ExceptionTypes} at {SourceLine}",
                nameof(User.UserName),
                LogSafeErrorDetails.ListTypes(exception),
                LogSafeErrorDetails.FindSourceLine(exception)
            );
            return new(null, IsUsernameTaken: true, problems);
        }

        if (HasError(result, nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            logger.LogInformation("Account not created, the username is taken");
            return new(null, IsUsernameTaken: true, problems);
        }

        ThrowIfFailed(result, "create an account");
        logger.LogInformation("Created account {UserId}", user.Id);
        return new(user.Id, IsUsernameTaken: false, problems);
    }

    /// <summary>Sets the password, unlocks the account and ends its sessions.</summary>
    /// <returns>False when the username is unknown or the password breaks the rules.</returns>
    public async Task<bool> SetPasswordAsync(string? username, string? password)
    {
        logger.LogDebug("Setting an account's password");
        var user =
            IsValidPassword(password) && username is not null
                ? await userManager.FindByNameAsync(username.Trim())
                : null;
        if (user is null)
        {
            logger.LogInformation("Password not set, unknown username or invalid password");
            return false;
        }

        for (var attempt = 1; ; attempt++)
        {
            user.PasswordHash = userManager.PasswordHasher.HashPassword(user, password!);
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
            // Saves the changes above too. Sessions with the old stamp are no longer valid
            var result = await userManager.UpdateSecurityStampAsync(user);
            // Every wrong password changes the account, so a save can meet a newer version of it
            if (
                attempt < MaxSaveAttempts
                && HasError(result, nameof(IdentityErrorDescriber.ConcurrencyFailure))
            )
            {
                await context.Entry(user).ReloadAsync();
                continue;
            }

            ThrowIfFailed(result, "set a password");
            logger.LogInformation("Set the password of account {UserId}", user.Id);
            return true;
        }
    }

    private static Dictionary<string, string[]> FindProblems(NewAccount account)
    {
        var problems = new Dictionary<string, string[]>();
        if (!UsernamePattern().IsMatch(account.Username ?? ""))
        {
            problems["username"] =
            [
                "Enter a username of 1 to 50 letters, digits, dots, hyphens or underscores.",
            ];
        }

        if (!IsValidName(account.FirstName))
        {
            problems["firstName"] = ["Enter a first name of 1 to 100 characters."];
        }

        if (!IsValidName(account.LastName))
        {
            problems["lastName"] = ["Enter a last name of 1 to 100 characters."];
        }

        if (!IsValidPassword(account.Password))
        {
            problems["password"] = ["Enter a password of 12 to 128 characters."];
        }

        return problems;
    }

    private static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= User.MaxNameLength;

    private static bool IsValidPassword(string? password) =>
        password?.Length is >= MinPasswordLength and <= MaxPasswordLength;

    private static bool IsDuplicate(DbUpdateException exception) =>
        // SQL Server's two errors for a value that must be unique
        exception.InnerException
            is SqlException { Number: 2601 or 2627 };

    private static bool HasError(IdentityResult result, string code) =>
        result.Errors.Any(error => error.Code == code);

    // Identity's descriptions can hold the username, so only its error codes are used
    private static void ThrowIfFailed(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Identity could not {action}: "
                    + string.Join(", ", result.Errors.Select(error => error.Code))
            );
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,50}$")]
    private static partial Regex UsernamePattern();
}
