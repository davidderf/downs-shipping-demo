namespace Downs.Database.Config;

internal sealed record DatabaseConfigSettings(
    string Server,
    string Database,
    string ApiIdentityName,
    Guid ApiIdentityClientId
)
{
    private const string ClientIdVariable = "API_IDENTITY_CLIENT_ID";

    public static DatabaseConfigSettings Read(Func<string, string?> getVariable)
    {
        return new(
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
}
