using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Downs.SignIn.Handlers;

/// <summary>Tells the page who is signed in, from the access token alone.</summary>
/// <remarks>
/// OpenIddict's own version of this address looks up the token in the database at each call.
/// </remarks>
internal sealed class UserInfoHandler(ILogger<UserInfoHandler> logger)
{
    public UserInfo Handle(ClaimsPrincipal user)
    {
        var userId = user.FindFirstValue(Claims.Subject);
        logger.LogDebug("Getting the name of account {UserId}", userId);
        return new(
            userId,
            user.FindFirstValue(Claims.GivenName),
            user.FindFirstValue(Claims.FamilyName)
        );
    }
}

/// <summary>Uses OpenID Connect's standard field names.</summary>
internal sealed record UserInfo(
    [property: JsonPropertyName(Claims.Subject)] string? UserId,
    [property: JsonPropertyName(Claims.GivenName)] string? FirstName,
    [property: JsonPropertyName(Claims.FamilyName)] string? LastName
)
{
    // A record's own version would print the names
    public override string ToString() => $"{nameof(UserInfo)} {UserId}";
}
