using Downs.SignIn.Handlers;
using Xunit;

namespace Downs.SignIn.Tests.Unit;

public sealed class UserInfoTests
{
    [Fact]
    public void UserInfo_AsText_IsOnlyItsId() =>
        Assert.Equal(
            "UserInfo example-id",
            new UserInfo("example-id", "Pat", "Example").ToString()
        );
}
