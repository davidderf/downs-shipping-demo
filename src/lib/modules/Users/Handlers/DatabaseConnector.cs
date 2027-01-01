using Downs.Modules.Users.Database;
using Microsoft.EntityFrameworkCore;

namespace Downs.Modules.Users.Handlers;

/// <summary>Connects to the database before other work in the same request needs it.</summary>
public sealed class DatabaseConnector(UsersDbContext context)
{
    /// <summary>
    /// The connection stays open for the rest of the request, so this adds no extra call.
    /// </summary>
    public Task ConnectAsync(CancellationToken cancellationToken) =>
        context.Database.OpenConnectionAsync(cancellationToken);
}
