using Downs.OperationsPortal.Api.Accounts;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Unit;

public sealed class AccountsKeyAuthenticationTests
{
    [Theory]
    [InlineData("example-key", "example-key", true)]
    [InlineData("example-key", "Example-key", false)]
    [InlineData("example-key", "example-ke", false)]
    [InlineData("example-key", "example-key ", false)]
    [InlineData("example-key", "example-key,example-key", false)]
    [InlineData("example-key", "", false)]
    [InlineData("example-key", null, false)]
    [InlineData("", "", false)]
    [InlineData("", null, false)]
    [InlineData(" ", " ", false)]
    [InlineData(null, "", false)]
    [InlineData(null, null, false)]
    public void IsCorrectKey_OnlyForTheKeyThatIsSetUp(
        string? expectedKey,
        string? receivedKey,
        bool isCorrect
    ) => Assert.Equal(isCorrect, AccountsKeyAuthentication.IsCorrectKey(expectedKey, receivedKey));
}
