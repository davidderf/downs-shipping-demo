using Downs.Modules.Users.Models;
using Xunit;

namespace Downs.Modules.Users.Tests.Unit;

public sealed class PrivateValuesTests
{
    private static readonly Guid Id = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void ActiveSession_AsText_IsOnlyItsId() =>
        Assert.Equal(
            $"ActiveSession {Id}",
            new ActiveSession(Id, Guid.Empty, "Pat", "Example", default).ToString()
        );

    [Fact]
    public void CheckedUser_AsText_IsOnlyItsId() =>
        Assert.Equal($"CheckedUser {Id}", new CheckedUser(Id, "example-stamp").ToString());

    [Fact]
    public void NewAccount_AsText_IsOnlyItsType() =>
        Assert.Equal(
            "NewAccount",
            new NewAccount("pat.example", "Pat", "Example", "example-password").ToString()
        );
}
