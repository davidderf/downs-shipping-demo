using Downs.Modules.Users.Database.Models;
using Microsoft.AspNetCore.Identity;

namespace Downs.Modules.Users.Tests.Integration;

/// <summary>
/// While it is on, every save fails as if another request had just changed the account.
/// </summary>
internal sealed class AccountAlwaysChanging : IUserValidator<User>
{
    public bool IsOn { get; set; }

    public int FailedSaves { get; private set; }

    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user)
    {
        if (!IsOn)
        {
            return Task.FromResult(IdentityResult.Success);
        }

        FailedSaves++;
        return Task.FromResult(
            IdentityResult.Failed(new IdentityErrorDescriber().ConcurrencyFailure())
        );
    }
}
