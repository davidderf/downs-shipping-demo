#:project ../../src/lib/modules/Users/Downs.Modules.Users.csproj
#:package Azure.Identity@1.21.0
#:property PublishAot=false

// Temporary. Checks what the API's identity can do in the live database, using the Azure CLI's
// sign-in. The log is public, so it shows only error types and SQL error numbers.
using Azure.Core;
using Azure.Identity;
using Downs.Modules.Users.Database;
using Downs.Modules.Users.Database.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

const int permissionDenied = 262;
const int loginFailed = 18456;

var hasFailed = false;
var address = new SqlConnectionStringBuilder
{
    DataSource = Environment.GetEnvironmentVariable("DATABASE_SERVER"),
    InitialCatalog = Environment.GetEnvironmentVariable("DATABASE_NAME"),
    Encrypt = SqlConnectionEncryptOption.Mandatory,
};
var credential = new AzureCliCredential();
await using var connection = new SqlConnection(address.ConnectionString)
{
    AccessTokenCallback = async (_, cancellationToken) =>
    {
        var token = await credential.GetTokenAsync(
            new TokenRequestContext(["https://database.windows.net/.default"]),
            cancellationToken
        );
        return new SqlAuthenticationToken(token.Token, token.ExpiresOn);
    },
};
await using var context = new UsersDbContext(UsersDbContext.CreateOptions(connection));

var user = new User { Id = Guid.NewGuid(), Email = "pat@example.com" };

await ExpectSuccess("add a row", async () =>
{
    context.Add(user);
    await context.SaveChangesAsync();
});
await ExpectSuccess("read the row", async () =>
    await context.Users.AsNoTracking().SingleAsync(row => row.Id == user.Id)
);
await ExpectSuccess("change the row", async () =>
{
    user.Email = "sam@example.com";
    await context.SaveChangesAsync();
});
await ExpectSuccess("delete the row", async () =>
{
    context.Remove(user);
    await context.SaveChangesAsync();
});
await ExpectSuccess("find no rows left", async () =>
{
    if (await context.Users.AnyAsync())
    {
        throw new InvalidOperationException();
    }
});
await ExpectRefusal("create a table", permissionDenied, () =>
    context.Database.ExecuteSqlAsync($"CREATE TABLE users.Trial (Id int)")
);

address.UserID = "made-up-user";
address.Password = Guid.NewGuid().ToString();
await using var passwordConnection = new SqlConnection(address.ConnectionString);
await ExpectRefusal("sign in with a username and password", loginFailed, () =>
    passwordConnection.OpenAsync()
);

return hasFailed ? 1 : 0;

async Task ExpectSuccess(string action, Func<Task> act)
{
    try
    {
        await act();
        Console.WriteLine($"ok    can {action}");
    }
    catch (Exception exception)
    {
        hasFailed = true;
        Console.WriteLine($"FAIL  can't {action}: {Describe(exception)}");
    }
}

async Task ExpectRefusal(string action, int expectedSqlError, Func<Task> act)
{
    try
    {
        await act();
        hasFailed = true;
        Console.WriteLine($"FAIL  can {action}");
    }
    catch (Exception exception) when (FindSqlError(exception) == expectedSqlError)
    {
        Console.WriteLine($"ok    can't {action}: {Describe(exception)}");
    }
    catch (Exception exception)
    {
        hasFailed = true;
        Console.WriteLine($"FAIL  unexpected error for \"{action}\": {Describe(exception)}");
    }
}

string Describe(Exception exception) =>
    $"{exception.GetType().Name}, SQL error {FindSqlError(exception)?.ToString() ?? "none"}";

int? FindSqlError(Exception? exception) =>
    exception is null ? null
    : exception is SqlException sqlException ? sqlException.Number
    : FindSqlError(exception.InnerException);
