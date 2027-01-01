using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Downs.Database.Config;

/// <summary>
/// Registers the Operations Portal's page as an app that people can sign in to, and says which
/// address it may return to.
/// </summary>
internal sealed class PortalClientRegistration(
    IOpenIddictApplicationManager clients,
    ILogger<PortalClientRegistration> logger
)
{
    private const string ClientId = "operations-portal";

    public async Task RegisterAsync(Uri portalOrigin, CancellationToken cancellationToken)
    {
        // The page sends this address, and the two must match exactly
        var pageAddress = new Uri(portalOrigin, "/");
        var client = new OpenIddictApplicationDescriptor
        {
            ClientId = ClientId,
            // Everyone can read the page's code, so it can't keep a secret
            ClientType = ClientTypes.Public,
            RedirectUris = { pageAddress },
            PostLogoutRedirectUris = { pageAddress },
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.EndSession,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
        };

        var existingClient = await clients.FindByClientIdAsync(ClientId, cancellationToken);
        if (existingClient is null)
        {
            await clients.CreateAsync(client, cancellationToken);
            logger.LogInformation("Registered {ClientId}", ClientId);
            return;
        }

        await clients.UpdateAsync(existingClient, client, cancellationToken);
        logger.LogInformation("Updated {ClientId}", ClientId);
    }
}
