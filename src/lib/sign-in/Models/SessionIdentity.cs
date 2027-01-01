using System.Collections.Immutable;
using System.Security.Claims;
using Downs.Modules.Users.Models;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Downs.SignIn.Models;

/// <summary>What the tokens say about a session.</summary>
internal static class SessionIdentity
{
    public static ClaimsPrincipal Create(
        ActiveSession session,
        string apiAudience,
        ImmutableArray<string> scopes
    )
    {
        var identity = new ClaimsIdentity(nameof(SignIn), Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, session.UserId.ToString());
        identity.SetClaim(SessionCookie.SessionIdClaim, session.SessionId.ToString());
        identity.SetClaim(Claims.AuthenticationTime, session.PasswordEnteredAt.ToUnixTimeSeconds());
        identity.SetClaim(Claims.GivenName, session.FirstName);
        identity.SetClaim(Claims.FamilyName, session.LastName);
        identity.SetScopes(scopes);
        identity.SetResources(apiAudience);
        // The ID token goes into the sign-out address, so it must never hold a name
        identity.SetDestinations(claim =>
            claim.Type is Claims.GivenName or Claims.FamilyName
                ? [Destinations.AccessToken]
                : [Destinations.AccessToken, Destinations.IdentityToken]
        );
        return new ClaimsPrincipal(identity);
    }
}
