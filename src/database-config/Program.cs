using Azure.Core;
using Azure.Identity;
using Downs.Database.Config;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(logging =>
    logging.AddSimpleConsole(console => console.SingleLine = true)
);

DatabaseConfigSettings settings;
try
{
    settings = DatabaseConfigSettings.Read(Environment.GetEnvironmentVariable);
}
catch (InvalidSettingException exception)
{
    loggerFactory
        .CreateLogger<Program>()
        .LogError(
            exception,
            "Can't configure the database: the environment variable {VariableName} is missing or invalid",
            exception.VariableName
        );
    return 1;
}

// Uses the sign-in that the deploy workflow made with the Azure CLI. DefaultAzureCredential could
// pick up the identity of the machine that GitHub runs on instead.
var credential = new AzureCliCredential();
var tokenRequest = new TokenRequestContext(["https://database.windows.net/.default"]);

await using var connection = new SqlConnection(
    new SqlConnectionStringBuilder
    {
        DataSource = settings.Server,
        InitialCatalog = settings.Database,
        Encrypt = SqlConnectionEncryptOption.Mandatory,
    }.ConnectionString
)
{
    AccessTokenCallback = async (_, cancellationToken) =>
    {
        var token = await credential.GetTokenAsync(tokenRequest, cancellationToken);
        return new SqlAuthenticationToken(token.Token, token.ExpiresOn);
    },
};

var waiter = new DatabaseWaiter(TimeProvider.System, loggerFactory.CreateLogger<DatabaseWaiter>());
var migrator = new DatabaseMigrator(loggerFactory.CreateLogger<DatabaseMigrator>());
var runner = new DatabaseConfigRunner(loggerFactory.CreateLogger<DatabaseConfigRunner>());

return await runner.RunAsync(
    [
        new("Wait for the database", token => waiter.WaitAsync(connection.OpenAsync, token)),
        new("Apply migrations", token => migrator.MigrateAsync(connection, token)),
        new("Give the API its access", async token =>
        {
            await ApiDatabaseAccess.EnsureUserAsync(
                connection,
                settings.ApiIdentityName,
                settings.ApiIdentityClientId,
                token
            );
            await ApiDatabaseAccess.SetRolesAsync(connection, settings.ApiIdentityName, token);
        }),
    ],
    CancellationToken.None
);
