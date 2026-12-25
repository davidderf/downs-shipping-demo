using Downs.OperationsPortal.Api.CommitVersion;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Unit;

public sealed class GetCommitVersionHandlerTests
{
    [Theory]
    [InlineData("1.0.0+abc123", "abc123")]
    [InlineData("1.0.0", "unknown")]
    [InlineData("1.0.0+", "unknown")]
    [InlineData("", "unknown")]
    [InlineData(null, "unknown")]
    public void FromInformationalVersion_ReturnsCommit(
        string? informationalVersion,
        string expectedCommit
    )
    {
        var commit = GetCommitVersionHandler.FromInformationalVersion(informationalVersion);

        Assert.Equal(expectedCommit, commit);
    }
}
