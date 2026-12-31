namespace Downs.Database.Config;

/// <param name="LocalConnectionString">
/// Set only when the portal runs locally. Then there is no Azure database.
/// </param>
internal sealed record DatabaseConfigSettings(
    Uri PortalOrigin,
    string? LocalConnectionString,
    AzureDatabaseSettings? Azure
)
{
    private const string PortalOriginVariable = "PORTAL_ORIGIN";
    private const string ClientIdVariable = "API_IDENTITY_CLIENT_ID";

    public static DatabaseConfigSettings Read(Func<string, string?> getVariable)
    {
        var portalOrigin =
            Uri.TryCreate(ReadRequired(PortalOriginVariable), UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp)
                ? address
                : throw new InvalidSettingException(PortalOriginVariable);
        var localConnectionString = getVariable("LOCAL_CONNECTION_STRING");
        return string.IsNullOrWhiteSpace(localConnectionString)
            ? new(portalOrigin, LocalConnectionString: null, ReadAzure())
            : new(portalOrigin, localConnectionString, Azure: null);

        AzureDatabaseSettings ReadAzure() =>
            new(
                ReadRequired("DATABASE_SERVER"),
                ReadRequired("DATABASE_NAME"),
                ReadRequired("API_IDENTITY_NAME"),
                Guid.TryParse(ReadRequired(ClientIdVariable), out var clientId)
                    ? clientId
                    : throw new InvalidSettingException(ClientIdVariable)
            );

        string ReadRequired(string variableName) =>
            getVariable(variableName) is { } value && !string.IsNullOrWhiteSpace(value)
                ? value
                : throw new InvalidSettingException(variableName);
    }

    // A record's own version would print the local database's password
    public override string ToString() => nameof(DatabaseConfigSettings);
}

internal sealed record AzureDatabaseSettings(
    string Server,
    string Database,
    string ApiIdentityName,
    Guid ApiIdentityClientId
);
