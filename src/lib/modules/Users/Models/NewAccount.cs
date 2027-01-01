namespace Downs.Modules.Users.Models;

/// <summary>An account to create, as the caller sent it. Nothing in it has been checked.</summary>
public sealed record NewAccount(
    string? Username,
    string? FirstName,
    string? LastName,
    string? Password
)
{
    // A record's own version would print the password and the names
    public override string ToString() => nameof(NewAccount);
}
