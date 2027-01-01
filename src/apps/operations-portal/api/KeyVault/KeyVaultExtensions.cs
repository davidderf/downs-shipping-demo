using Azure.Identity;

namespace Downs.OperationsPortal.Api.KeyVault;

internal static class KeyVaultExtensions
{
    private const string AddressSetting = "KeyVault:Address";
    private const string IdentitySetting = "KeyVault:IdentityClientId";

    /// <summary>
    /// Adds the secrets in Key Vault to the settings, such as SignIn--SigningKey as
    /// SignIn:SigningKey. Does nothing without an address, which only the live site has.
    /// </summary>
    internal static void AddKeyVault(this ConfigurationManager configuration)
    {
        var address = configuration[AddressSetting];
        if (string.IsNullOrWhiteSpace(address))
        {
            return;
        }

        if (
            !Uri.TryCreate(address, UriKind.Absolute, out var vault)
            || vault.Scheme != Uri.UriSchemeHttps
        )
        {
            throw new InvalidOperationException(
                $"The {AddressSetting} setting must be the vault's HTTPS address."
            );
        }

        var clientId = configuration[IdentitySetting];
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException(
                $"The {IdentitySetting} setting must be the client ID of the API's identity."
            );
        }

        configuration.AddAzureKeyVault(
            vault,
            new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId))
        );
    }
}
