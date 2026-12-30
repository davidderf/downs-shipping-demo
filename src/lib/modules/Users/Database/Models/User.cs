using Microsoft.AspNetCore.Identity;

namespace Downs.Modules.Users.Database.Models;

public sealed class User : IdentityUser<Guid>
{
    public const int MaxNameLength = 100;

    public required string FirstName { get; set; }

    public required string LastName { get; set; }
}
