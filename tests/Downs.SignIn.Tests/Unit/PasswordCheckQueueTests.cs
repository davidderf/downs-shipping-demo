using Downs.SignIn.Handlers;
using Xunit;

namespace Downs.SignIn.Tests.Unit;

public sealed class PasswordCheckQueueTests
{
    [Fact]
    public async Task SameUsername_TakesTurnsInOrder()
    {
        var queue = new PasswordCheckQueue();
        using var first = queue.TryJoin("pat.example")!;
        using var second = queue.TryJoin(" PAT.Example ")!;

        await first.WaitForTurnAsync();
        var secondTurn = second.WaitForTurnAsync();
        Assert.False(secondTurn.IsCompleted);
        first.Dispose();

        await secondTurn.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task OtherUsername_DoesNotWait()
    {
        var queue = new PasswordCheckQueue();
        using var pat = queue.TryJoin("pat.example")!;
        await pat.WaitForTurnAsync();

        using var sam = queue.TryJoin("sam.example")!;

        Assert.True(sam.WaitForTurnAsync().IsCompleted);
    }

    [Fact]
    public async Task SameUsername_HasRoomForThree_AndAgainWhenOneLeaves()
    {
        var queue = new PasswordCheckQueue();
        using var first = queue.TryJoin("pat.example")!;
        using var second = queue.TryJoin("pat.example");
        using var third = queue.TryJoin("pat.example");
        Assert.NotNull(second);
        Assert.NotNull(third);
        Assert.Null(queue.TryJoin("Pat.Example"));

        await first.WaitForTurnAsync();
        first.Dispose();

        using var next = queue.TryJoin("pat.example");
        Assert.NotNull(next);
        Assert.Null(queue.TryJoin("pat.example"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task NoUsername_TakesTurnsToo(string? username)
    {
        var queue = new PasswordCheckQueue();
        using var place = queue.TryJoin(username)!;

        await place.WaitForTurnAsync();
    }
}
