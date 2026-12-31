using Azure.Core;
using Azure.Identity;
using Downs.Database.Config;
using Downs.Modules.Users.Database;
using Downs.Modules.Users.Extensions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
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

await using var connection = CreateConnection(settings);
await using var services = new ServiceCollection()
    .AddSingleton<ILoggerFactory>(loggerFactory)
    .AddLogging()
    .AddUsersModule(connection.ConnectionString)
    // Every step shares the connection, because only it knows how to sign in to Azure
    .AddScoped(_ => new UsersDbContext(UsersDbContext.CreateOptions(connection)))
    .AddScoped<PortalClientRegistration>()
    .AddScoped<OldSignInRecords>()
    .BuildServiceProvider();

var waiter = new DatabaseWaiter(TimeProvider.System, loggerFactory.CreateLogger<DatabaseWaiter>());
var migrator = new DatabaseMigrator(loggerFactory.CreateLogger<DatabaseMigrator>());
var runner = new DatabaseConfigRunner(loggerFactory.CreateLogger<DatabaseConfigRunner>());

List<ConfigStep> steps =
[
    new("Wait for the database", token => waiter.WaitAsync(connection.OpenAsync, token)),
    new("Apply migrations", token => migrator.MigrateAsync(connection, token)),
    new("Register the Operations Portal", token =>
        UseAsync<PortalClientRegistration>(registration =>
            registration.RegisterAsync(settings.PortalOrigin, token)
        )
    ),
    new("Delete old sign-in records", token =>
        UseAsync<OldSignInRecords>(records => records.DeleteAsync(token))
    ),
];
if (settings.Azure is { } azure)
{
    steps.Add(new("Give the API its access", async token =>
        {
            await ApiDatabaseAccess.EnsureUserAsync(
                connection,
                azure.ApiIdentityName,
                azure.ApiIdentityClientId,
                token
            );
            await ApiDatabaseAccess.SetRolesAsync(connection, azure.ApiIdentityName, token);
        }));
}

if (settings.LocalConnectionString is { } localConnectionString)
{
    steps.Insert(
        0,
        new("Create the local database if it's missing", token =>
            waiter.WaitAsync(
                attempt => LocalDatabaseCreator.EnsureCreatedAsync(localConnectionString, attempt),
                token
            )
        )
    );
}

return await runner.RunAsync(steps, CancellationToken.None);

async Task UseAsync<TService>(Func<TService, Task> work)
    where TService : notnull
{
    await using var scope = services.CreateAsyncScope();
    await work(scope.ServiceProvider.GetRequiredService<TService>());
}

static SqlConnection CreateConnection(DatabaseConfigSettings settings)
{
    if (settings.Azure is not { } azure)
    {
        return new SqlConnection(settings.LocalConnectionString);
    }

    // Uses the sign-in that the deploy workflow made with the Azure CLI. DefaultAzureCredential
    // could pick up the identity of the machine that GitHub runs on instead.
    var credential = new AzureCliCredential();
    var tokenRequest = new TokenRequestContext(["https://database.windows.net/.default"]);
    return new SqlConnection(
        new SqlConnectionStringBuilder
        {
            DataSource = azure.Server,
            InitialCatalog = azure.Database,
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
}
