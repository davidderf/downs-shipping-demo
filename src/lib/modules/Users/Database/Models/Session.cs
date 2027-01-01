namespace Downs.Modules.Users.Database.Models;

/// <summary>One sign-in by one person in one browser.</summary>
public sealed class Session
{
    public Guid Id { get; init; }

    public Guid UserId { get; init; }

    public DateTimeOffset PasswordEnteredAt { get; init; }

    public DateTimeOffset LastRenewedAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }

    /// <summary>
    /// The user's security stamp when they signed in. Setting a new password changes the user's
    /// stamp, so a session with an old one is no longer valid.
    /// </summary>
    public required string SecurityStamp { get; init; }
}
