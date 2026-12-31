namespace Downs.Modules.Users.Models;

/// <summary>Someone who entered the correct password.</summary>
/// <param name="SecurityStamp">
/// The stamp that belongs to that password. It changes with every new password.
/// </param>
public sealed record CheckedUser(Guid UserId, string SecurityStamp)
{
    // A record's own version would print the stamp
    public override string ToString() => $"{nameof(CheckedUser)} {UserId}";
}
