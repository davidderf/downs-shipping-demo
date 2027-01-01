using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Downs.Modules.Users.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Downs.Modules.Users.Handlers;

/// <summary>Checks a username and password, and locks the account after too many wrong ones.</summary>
public sealed class PasswordCheckHandler(
    UserManager<User> userManager,
    UsersDbContext context,
    ILogger<PasswordCheckHandler> logger
)
{
    private const int MaxSaveAttempts = 10;

    // Of a password that nobody knows
    private static readonly string UnknownUserHash = new PasswordHasher<User>().HashPassword(
        UnknownUser,
        Guid.NewGuid().ToString()
    );

    private static User UnknownUser => new() { FirstName = "", LastName = "" };

    /// <returns>
    /// Null for a wrong password, an unknown username and a locked account. The caller must not
    /// tell them apart. Each does the same hashing, but not the same number of database calls, so the
    /// caller must hide the difference in time too.
    /// </returns>
    public async Task<CheckedUser?> CheckAsync(string? username, string? password)
    {
        logger.LogDebug("Checking a password");
        // Phone keyboards often add a space after a word
        var user = await userManager.FindByNameAsync(username?.Trim() ?? "");
        if (user is null)
        {
            userManager.PasswordHasher.VerifyHashedPassword(
                UnknownUser,
                UnknownUserHash,
                password ?? ""
            );
            logger.LogInformation("Password check refused, unknown username");
            return null;
        }

        for (var attempt = 1; attempt <= MaxSaveAttempts; attempt++)
        {
            var isCorrect = await userManager.CheckPasswordAsync(user, password ?? "");
            if (await userManager.IsLockedOutAsync(user))
            {
                logger.LogInformation(
                    "Password check refused, account {UserId} is locked",
                    user.Id
                );
                return null;
            }

            if (await TrySaveResultAsync(user, isCorrect))
            {
                return isCorrect ? Accept(user) : await RefuseAsync(user);
            }

            // Another request changed the account first. Without another try, wrong passwords sent
            // at the same moment would count as one
            await context.Entry(user).ReloadAsync();
        }

        throw new InvalidOperationException(
            $"The result of a password check could not be saved in {MaxSaveAttempts} attempts."
        );
    }

    /// <returns>False when another request changed the account after it was read.</returns>
    private async Task<bool> TrySaveResultAsync(User user, bool isCorrect)
    {
        if (!isCorrect)
        {
            return (await userManager.AccessFailedAsync(user)).Succeeded;
        }

        if (user.AccessFailedCount > 0)
        {
            return (await userManager.ResetAccessFailedCountAsync(user)).Succeeded;
        }

        // There is no count to reset, so Identity would not notice that wrong passwords sent at the
        // same moment have locked the account, or that its password is new
        return await context.Users.AnyAsync(current =>
            current.Id == user.Id && current.ConcurrencyStamp == user.ConcurrencyStamp
        );
    }

    private CheckedUser Accept(User user)
    {
        logger.LogDebug("Password accepted for account {UserId}", user.Id);
        return new(user.Id, user.SecurityStamp!);
    }

    private async Task<CheckedUser?> RefuseAsync(User user)
    {
        if (await userManager.IsLockedOutAsync(user))
        {
            logger.LogWarning(
                "Locked account {UserId} after too many wrong passwords in a row",
                user.Id
            );
        }
        else
        {
            logger.LogInformation(
                "Password check refused, wrong password for account {UserId}",
                user.Id
            );
        }

        return null;
    }
}
