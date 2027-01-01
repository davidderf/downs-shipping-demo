using Downs.OperationsPortal.Api.Accounts;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Unit;

public sealed class PrivateValuesTests
{
    [Fact]
    public void CreatedAccountResponse_AsText_IsOnlyItsType() =>
        Assert.Equal(
            "CreatedAccountResponse",
            new CreatedAccountResponse(Guid.Empty, "pat.example", "Pat", "Example").ToString()
        );

    [Fact]
    public void SetPasswordRequest_AsText_IsOnlyItsType() =>
        Assert.Equal(
            "SetPasswordRequest",
            new SetPasswordRequest("pat.example", "example-password").ToString()
        );
}
