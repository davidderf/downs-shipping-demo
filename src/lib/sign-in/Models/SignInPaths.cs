using Microsoft.AspNetCore.WebUtilities;

namespace Downs.SignIn.Models;

internal static class SignInPaths
{
    public const string SignIn = "/sign-in";
    public const string Trouble = "/sign-in/trouble";
    public const string Authorize = "/connect/authorize";
    public const string Token = "/connect/token";
    public const string UserInfo = "/connect/userinfo";

    public static string ToSignIn(string returnAddress) => AddReturn(SignIn, returnAddress);

    public static string ToTrouble(string returnAddress) => AddReturn(Trouble, returnAddress);

    /// <summary>
    /// Only our own OAuth address, because a link could otherwise use the sign-in page to send
    /// someone to another website.
    /// </summary>
    public static bool CanReturnTo(string? address) =>
        address is not null
        && address.StartsWith($"{Authorize}?", StringComparison.Ordinal)
        && address.All(character => character is > ' ' and <= '~');

    private static string AddReturn(string path, string returnAddress) =>
        QueryHelpers.AddQueryString(path, "returnAddress", returnAddress);
}
