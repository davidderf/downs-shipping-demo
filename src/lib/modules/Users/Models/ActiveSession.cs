namespace Downs.Modules.Users.Models;

/// <summary>A session that is still allowed to continue, and whose it is.</summary>
public sealed record ActiveSession(
    Guid SessionId,
    Guid UserId,
    string FirstName,
    string LastName,
    DateTimeOffset PasswordEnteredAt
)
{
    // A record's own version would print the names
    public override string ToString() => $"{nameof(ActiveSession)} {SessionId}";
}
