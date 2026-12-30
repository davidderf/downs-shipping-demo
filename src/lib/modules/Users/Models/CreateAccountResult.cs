namespace Downs.Modules.Users.Models;

/// <param name="UserId">The new account's ID, or null when no account was created.</param>
/// <param name="Problems">What to fix, by field: username, firstName, lastName or password.</param>
public sealed record CreateAccountResult(
    Guid? UserId,
    bool IsUsernameTaken,
    IReadOnlyDictionary<string, string[]> Problems
);
