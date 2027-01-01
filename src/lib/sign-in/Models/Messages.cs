namespace Downs.SignIn.Models;

internal static class Messages
{
    /// <summary>
    /// The same for every reason, so that nobody can find out which usernames exist or are locked.
    /// </summary>
    public const string Refused = "Username or password is incorrect.";

    public const string Trouble =
        "We're having trouble signing you in. Please try again in a few minutes.";

    public const string SignOutTrouble =
        "We couldn't finish signing you out. Please try again in a few minutes.";
}
