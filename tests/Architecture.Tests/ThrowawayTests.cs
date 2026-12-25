using Xunit;

namespace Downs.Architecture.Tests;

public sealed class ThrowawayTests
{
    [Fact]
    public void FailingTest_BlocksTheMerge() =>
        Assert.Fail("Fails on purpose, to check that GitHub blocks the merge.");
}
